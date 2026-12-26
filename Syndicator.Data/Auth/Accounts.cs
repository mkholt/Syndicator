namespace Syndicator.Data.Auth;

public enum AccountStatus { Pending, Active, Suspended }

public sealed class Account
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public required string DisplayName { get; set; }
    public string? Email { get; set; }
    public bool Administrator { get; set; }
    public AccountStatus Status { get; set; }
    public Guid SessionVersion { get; set; } = Guid.NewGuid();
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginUtc { get; set; }
}

public sealed class ExternalIdentity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Issuer { get; set; }
    public required string Subject { get; set; }
    public required string Provider { get; set; }
    public required Account Account { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class Invitation
{
    public required string Id { get; set; } // SHA-256 digest, never the bearer code
    public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow.AddDays(1);
}
