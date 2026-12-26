using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Auth;
using Syndicator.Services.Security;

namespace Syndicator.Backend;

public record LoginRequest(string Nonce, Dictionary<string, string> Credentials, string? Code);

public static class AuthEndpoints
{
    public static void MapReaderAuthentication(this WebApplication app, LoginSettings settings)
    {
        var providers = app.Services.GetRequiredService<ProviderRegistry>().ById;
        var challenges = app.Services.GetRequiredService<LoginChallenges>();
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
                providers = providers.Values.Select(p => new { id = p.Id, settings = p.BrowserSettings }),
                identities = await db.ExternalIdentities.Where(i => i.Account.Id == id).Select(i => new { i.Id, i.Provider }).ToListAsync()
            };
        });
        auth.MapPost("/challenge/{provider}", (string provider, HttpContext http) =>
        {
            if (!providers.ContainsKey(provider)) return Results.NotFound();
            if (string.IsNullOrEmpty(http.Request.Headers["X-CSRF"])) return Results.BadRequest();
            return Results.Ok(new { nonce = challenges.Start(http, provider) });
        });

        async Task<IResult> CompleteAsync(string provider, LoginRequest request, HttpContext http, Accounts accounts, bool link)
        {
            if (!providers.TryGetValue(provider, out var handler)) return Results.NotFound();
            if (request.Credentials == null || link != http.User.Identity!.IsAuthenticated || !challenges.Consume(http, provider, request.Nonce))
                return Results.BadRequest();
            var profile = await handler.ValidateAsync(new(request.Nonce, request.Credentials), http.RequestAborted);
            if (profile == null) return Results.Unauthorized();
            var digest = !link && request.Code?.Trim() is { Length: > 0 } code ? Accounts.Digest(code) : null;
            var admission = await accounts.AdmitAsync(profile, digest, http.User.FindFirstValue(ClaimTypes.NameIdentifier));
            if (admission.Account != null) await ReaderAuthentication.IssueSessionAsync(http, admission.Account);
            return Results.Ok(new { admission.Error });
        }

        auth.MapPost("/login/{provider}", (string provider, LoginRequest request, HttpContext http, Accounts accounts) =>
            CompleteAsync(provider, request, http, accounts, false));
        auth.MapPost("/link/{provider}", (string provider, LoginRequest request, HttpContext http, Accounts accounts) =>
            CompleteAsync(provider, request, http, accounts, true)).RequireAuthorization();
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
}
