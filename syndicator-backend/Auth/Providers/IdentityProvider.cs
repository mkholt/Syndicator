namespace Syndicator.Backend;

public record LoginProof(string Nonce, IReadOnlyDictionary<string, string> Credentials);

public interface IIdentityProvider
{
    string Id { get; }
    object BrowserSettings { get; }
    Task<Profile?> ValidateAsync(LoginProof proof, CancellationToken cancellation);
}

public sealed class ProviderRegistry(IEnumerable<IIdentityProvider> providers)
{
    public IReadOnlyDictionary<string, IIdentityProvider> ById { get; } = providers.ToDictionary(p => p.Id);
}
