using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Auth;
using Syndicator.Services.Security;

namespace Syndicator.Backend;

public static class AuthEndpoints
{
    public static void MapReaderAuthentication(this WebApplication app, LoginSettings settings)
    {
        var auth = app.MapGroup("/api/auth");
        auth.MapGet("/session", async (HttpContext http, IAntiforgery csrf, SyndicatorContext db) =>
        {
            var id = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return new
            {
                csrf = csrf.GetAndStoreTokens(http).RequestToken,
                userId = id,
                name = http.User.FindFirstValue("name"),
                registrationMode = settings.RegistrationMode,
                administrator = http.User.IsInRole(AppRole.Administrators),
                providers = settings.Providers.Select(p => new { id = p.Key, name = p.Value.DisplayName ?? p.Key }),
                identities = await db.ExternalIdentities.Where(i => i.Account.Id == id).Select(i => new { i.Id, i.Provider }).ToListAsync()
            };
        });
        auth.MapPost("/login/{provider}", (string provider, HttpContext http) => StartAsync(http, settings, provider, false));
        auth.MapPost("/link/{provider}", (string provider, HttpContext http) => StartAsync(http, settings, provider, true)).RequireAuthorization();
        auth.MapDelete("/identities/{id:guid}", async (Guid id, HttpContext http, Accounts accounts) =>
        {
            if (!await accounts.UnlinkAsync(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!, id)) return Results.Conflict();
            return await SignOutAsync(http);
        }).RequireAuthorization();
        auth.MapPost("/logout", (Delegate)SignOutAsync).RequireAuthorization();

        var admin = auth.MapGroup("/admin").RequireAuthorization(AuthorizationPolicies.AdministratorRequired);
        admin.MapPost("/invitations", async (Accounts accounts) => new { code = await accounts.InviteAsync() });
        admin.MapGet("/accounts", (SyndicatorContext db) => db.Accounts.OrderBy(a => a.CreatedUtc)
            .Select(a => new { a.Id, a.DisplayName, a.Email, a.Administrator, a.Status }).ToListAsync());
        admin.MapPut("/accounts/{id}/{action}", async (string id, string action, SyndicatorContext db, ClaimsPrincipal user) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var account = await db.Accounts.FindAsync(id);
            if (account == null) return Results.NotFound();
            if (account.Id == user.FindFirstValue(ClaimTypes.NameIdentifier)) return Results.Conflict();
            switch (action)
            {
                case "activate": account.Status = AccountStatus.Active; break;
                case "suspend": account.Status = AccountStatus.Suspended; break;
                case "promote" when account.Status == AccountStatus.Active: account.Administrator = true; break;
                case "demote": account.Administrator = false; break;
                default: return Results.BadRequest();
            }
            if ((!account.Administrator || account.Status != AccountStatus.Active) &&
                !await db.Accounts.AnyAsync(a => a.Id != id && a.Administrator && a.Status == AccountStatus.Active))
                return Results.Conflict();
            account.SessionVersion = Guid.NewGuid();
            await db.SaveAccountsAsync();
            await transaction.CommitAsync();
            return Results.NoContent();
        });
    }

    private static async Task<IResult> SignOutAsync(HttpContext http)
    {
        await http.SignOutAsync(ReaderAuthentication.Cookie);
        return Results.NoContent();
    }

    private static async Task<IResult> StartAsync(HttpContext http, LoginSettings settings, string provider, bool link)
    {
        if (!settings.Providers.ContainsKey(provider)) return Results.NotFound();
        if (!http.Request.HasFormContentType || link != http.User.Identity!.IsAuthenticated) return Results.BadRequest();
        var form = await http.Request.ReadFormAsync();
        var properties = new AuthenticationProperties { RedirectUri = "/" };
        if (link) properties.Items["link"] = http.User.FindFirstValue(ReaderAuthentication.SessionId);
        else if (form["code"].ToString().Trim() is { Length: > 0 } code) properties.Items["invite"] = Accounts.Digest(code);
        return Results.Challenge(properties, ["oidc-" + provider]);
    }
}
