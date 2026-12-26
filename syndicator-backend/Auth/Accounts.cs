using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Auth;

namespace Syndicator.Backend;

public enum RegistrationMode { InviteOnly, ApprovalRequired, Open, Disabled }
public record Profile(string Provider, string Issuer, string Subject, string? Name, string? Email);
public record Admission(Account? Account, string? Error = null);

public sealed class Accounts(SyndicatorContext db, LoginSettings settings, ProviderRegistry providers)
{
    public static string Digest(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    public async Task<string> InviteAsync()
    {
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        await db.Invitations.Where(i => i.ExpiresUtc <= DateTime.UtcNow).ExecuteDeleteAsync();
        db.Invitations.Add(new Invitation { Id = Digest(code) });
        await db.SaveAccountsAsync();
        return code;
    }

    // Serialize enrollment and unlink operations, including first-admin and last-login checks.
    public async Task<Admission> AdmitAsync(Profile profile, string? digest, string? linkTo = null)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var identity = await db.ExternalIdentities.Include(i => i.Account)
            .SingleOrDefaultAsync(i => i.Issuer == profile.Issuer && i.Subject == profile.Subject);
        Account account;
        if (identity != null)
        {
            account = identity.Account;
            if (linkTo != null && linkTo != account.Id) return new(null, "linked");
            identity.Provider = profile.Provider;
        }
        else
        {
            if (linkTo != null)
            {
                account = await db.Accounts.SingleAsync(a => a.Id == linkTo);
            }
            else
            {
                var first = !await db.Accounts.AnyAsync(a => a.Administrator);
                if (first && (settings.SetupCode == null || digest != Digest(settings.SetupCode)))
                    return new(null, "setup");
                if (!first && settings.RegistrationMode == RegistrationMode.Disabled) return new(null, "closed");
                if (!first && settings.RegistrationMode == RegistrationMode.InviteOnly)
                {
                    var invite = await db.Invitations.SingleOrDefaultAsync(i => i.Id == digest && i.ExpiresUtc > DateTime.UtcNow);
                    if (invite == null) return new(null, "invite");
                    db.Remove(invite);
                }
                account = new Account
                {
                    Administrator = first,
                    DisplayName = profile.Name ?? profile.Email ?? profile.Provider,
                    Email = profile.Email,
                    Status = !first && settings.RegistrationMode == RegistrationMode.ApprovalRequired
                        ? AccountStatus.Pending : AccountStatus.Active
                };
            }
            db.ExternalIdentities.Add(new ExternalIdentity
            {
                Account = account, Provider = profile.Provider, Issuer = profile.Issuer, Subject = profile.Subject
            });
        }
        if (account.Status == AccountStatus.Suspended) return new(null, "denied");
        if (account.Status == AccountStatus.Active) account.LastLoginUtc = DateTime.UtcNow;
        await db.SaveAccountsAsync();
        await transaction.CommitAsync();
        return account.Status == AccountStatus.Pending ? new(null, "pending") : new(account);
    }

    public async Task<bool> UnlinkAsync(string owner, Guid id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var identities = await db.ExternalIdentities.Include(i => i.Account).Where(i => i.Account.Id == owner).ToListAsync();
        var target = identities.SingleOrDefault(i => i.Id == id);
        if (target == null || !identities.Any(i => i.Id != id && providers.ById.ContainsKey(i.Provider))) return false;
        target.Account.SessionVersion = Guid.NewGuid();
        db.Remove(target);
        await db.SaveAccountsAsync();
        await transaction.CommitAsync();
        return true;
    }
}
