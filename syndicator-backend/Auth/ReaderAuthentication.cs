using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Auth;
using Syndicator.Services.Security;

namespace Syndicator.Backend;

public sealed class ProviderSettings
{
    public string? DisplayName { get; set; }
    public string Authority { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string[] Scopes { get; set; } = ["openid", "profile", "email"];
}

public sealed class LoginSettings
{
    public Uri? PublicOrigin { get; set; }
    public string? KeyDirectory { get; set; }
    public string? SetupCode { get; set; }
    public RegistrationMode RegistrationMode { get; set; } = RegistrationMode.InviteOnly;
    public Dictionary<string, ProviderSettings> Providers { get; set; } = new();
}

public static class ReaderAuthentication
{
    internal const string Cookie = CookieAuthenticationDefaults.AuthenticationScheme;
    internal const string SessionId = "reader_session";
    private const string Version = "reader_version";

    public static LoginSettings AddReaderAuthentication(this IServiceCollection services, IConfiguration config)
    {
        var settings = config.GetSection("Authentication").Get<LoginSettings>() ?? new();
        if (!Enum.IsDefined(settings.RegistrationMode) || settings.SetupCode is { Length: < 32 } ||
            settings.PublicOrigin is { } origin && (!origin.IsAbsoluteUri || origin.Scheme != "https" ||
                origin.PathAndQuery != "/" || origin.Fragment != "" || origin.UserInfo != ""))
            throw new InvalidOperationException("Check Authentication registration mode, HTTPS origin and setup code (32+ characters).");
        services.AddSingleton(settings);
        services.AddScoped<Accounts>();
        var protection = services.AddDataProtection().SetApplicationName("Syndicator");
        if (settings.KeyDirectory != null) protection.PersistKeysToFileSystem(new DirectoryInfo(settings.KeyDirectory));
        services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-CSRF";
            o.Cookie.Name = "__Host-Syndicator-CSRF";
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.Path = "/";
        });
        var auth = services.AddAuthentication(Cookie).AddCookie(Cookie, options =>
        {
            options.Cookie.Name = "__Host-Syndicator";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromHours(12);
            options.SlidingExpiration = false;
            options.Events.OnValidatePrincipal = ValidateAsync;
            options.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
            options.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
        });
        foreach (var (id, provider) in settings.Providers)
        {
            if (!Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{1,64}\z") || !Uri.TryCreate(provider.Authority, UriKind.Absolute, out var uri)
                || uri.Scheme != "https" || string.IsNullOrWhiteSpace(provider.ClientId) || string.IsNullOrWhiteSpace(provider.ClientSecret))
                throw new InvalidOperationException($"Invalid OIDC provider {id}: supply HTTPS Authority, ClientId and ClientSecret.");
            auth.AddOpenIdConnect("oidc-" + id, options =>
            {
                options.Authority = provider.Authority;
                options.ClientId = provider.ClientId;
                options.ClientSecret = provider.ClientSecret;
                options.SignInScheme = Cookie;
                options.CallbackPath = "/api/auth/callback/" + id;
                options.RemoteSignOutPath = PathString.Empty;
                options.ResponseType = "code";
                options.ResponseMode = "query";
                options.UsePkce = true;
                options.MapInboundClaims = false;
                options.ClaimActions.Clear(); // Keep validated iss and sub for the local identity key.
                options.Scope.Clear();
                options.Scope.Add("openid");
                foreach (var scope in provider.Scopes) options.Scope.Add(scope);
                options.Events.OnTicketReceived = context => CompleteAsync(context, id);
                options.Events.OnRemoteFailure = context =>
                {
                    context.HandleResponse();
                    context.Response.Redirect("/?auth=failed");
                    return Task.CompletedTask;
                };
            });
        }
        return settings;
    }

    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        // Don't resolve the request's owner-filtered context until authentication finishes.
        await using var scope = context.HttpContext.RequestServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SyndicatorContext>();
        var principal = context.Principal!;
        var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id);
        if (account?.Status != AccountStatus.Active || account.SessionVersion.ToString() != principal.FindFirstValue(Version)
            || account.Administrator != principal.IsInRole(AppRole.Administrators))
            context.RejectPrincipal();
    }

    private static async Task CompleteAsync(TicketReceivedContext context, string provider)
    {
        // Only after the OIDC handler has validated the entire response, including nonce.
        var external = context.Principal!;
        var issuer = external.FindFirstValue("iss");
        var subject = external.FindFirstValue("sub");
        var current = (await context.HttpContext.AuthenticateAsync(Cookie)).Principal;
        var state = context.Properties!;
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(subject) ||
            state.GetString("link") != current?.FindFirstValue(SessionId))
        {
            context.HandleResponse();
            context.Response.Redirect("/?auth=failed");
            return;
        }
        var accounts = context.HttpContext.RequestServices.GetRequiredService<Accounts>();
        var admission = await accounts.AdmitAsync(new(provider, issuer, subject, external.FindFirstValue("name"),
            external.FindFirstValue("email")), state.GetString("invite"), current?.FindFirstValue(ClaimTypes.NameIdentifier));
        if (admission.Account is not { } account)
        {
            context.HandleResponse();
            context.Response.Redirect("/?auth=" + admission.Error);
            return;
        }
        var identity = new ClaimsIdentity(Cookie);
        identity.AddClaim(new(ClaimTypes.NameIdentifier, account.Id));
        identity.AddClaim(new("name", account.DisplayName));
        identity.AddClaim(new("preferred_username", account.Email ?? account.DisplayName));
        identity.AddClaim(new(ClaimTypes.Role, AppRole.User));
        if (account.Administrator) identity.AddClaim(new(ClaimTypes.Role, AppRole.Administrators));
        identity.AddClaim(new(Version, account.SessionVersion.ToString()));
        identity.AddClaim(new(SessionId, Guid.NewGuid().ToString()));
        context.Principal = new ClaimsPrincipal(identity);
        context.Properties = new AuthenticationProperties();
        context.ReturnUri = "/";
    }
}
