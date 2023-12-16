namespace Syndicator.Data.Auth
{
    public interface IGetClaimsProvider
    {
        string? UserId { get; }

        string? Username { get; }

        string? Name { get; }
    }
}
