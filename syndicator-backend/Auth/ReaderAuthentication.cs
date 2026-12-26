using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Auth;
using Syndicator.Services.Security;

namespace Syndicator.Backend;

public sealed class LoginSettings
{
    public Uri? PublicOrigin { get; set; }
    public string? KeyDirectory { get; set; }
    public string? SetupCode { get; set; }
    public RegistrationMode RegistrationMode { get; set; } = RegistrationMode.InviteOnly;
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
        services.AddAuthentication(Cookie).AddCookie(Cookie, options =>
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
        services.AddSingleton<LoginChallenges>();
        services.AddSingleton<ProviderRegistry>();
        services.AddSingleton<ISigningKeys, DiscoveryKeys>();
        var auth = config.GetSection("Authentication");
        GoogleProvider.Register(services, auth.GetSection("Google"));
        MicrosoftProvider.Register(services, auth.GetSection("Microsoft"));
        return settings;
    }

    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        // Don't resolve the request's owner-filtered context until authentication finishes.
        await using var scope = context.HttpContext.RequestServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SyndicatorContext>();
        if (!await IsCurrentAsync(db, context.Principal!, context.HttpContext.RequestAborted))
            context.RejectPrincipal();
    }

    internal static async Task<bool> IsCurrentAsync(SyndicatorContext db, ClaimsPrincipal principal, CancellationToken token)
    {
        var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, token);
        return account?.Status == AccountStatus.Active && account.SessionVersion.ToString() == principal.FindFirstValue(Version)
            && account.Administrator == principal.IsInRole(AppRole.Administrators);
    }

    internal static Task IssueSessionAsync(HttpContext http, Account account)
    {
        var identity = new ClaimsIdentity(Cookie);
        identity.AddClaim(new(ClaimTypes.NameIdentifier, account.Id));
        identity.AddClaim(new("name", account.DisplayName));
        identity.AddClaim(new("preferred_username", account.Email ?? account.DisplayName));
        identity.AddClaim(new(ClaimTypes.Role, AppRole.User));
        if (account.Administrator) identity.AddClaim(new(ClaimTypes.Role, AppRole.Administrators));
        identity.AddClaim(new(Version, account.SessionVersion.ToString()));
        identity.AddClaim(new(SessionId, Guid.NewGuid().ToString()));
        return http.SignInAsync(Cookie, new ClaimsPrincipal(identity));
    }
}
