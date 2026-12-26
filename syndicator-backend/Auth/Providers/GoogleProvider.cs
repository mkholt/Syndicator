namespace Syndicator.Backend;

internal sealed class GoogleProvider(ISigningKeys keys, string clientId)
    : JwtProvider(keys, "https://accounts.google.com")
{
    public static void Register(IServiceCollection services, IConfigurationSection section)
    {
        if (!section.Exists()) return;
        var id = section["ClientId"];
        if (string.IsNullOrWhiteSpace(id)) throw new InvalidOperationException("Supply Google ClientId.");
        services.AddSingleton<IIdentityProvider>(sp => new GoogleProvider(sp.GetRequiredService<ISigningKeys>(), id));
    }

    public override string Id => "Google";
    public override object BrowserSettings => new { clientId };

    public override async Task<Profile?> ValidateAsync(LoginProof proof, CancellationToken cancellation)
    {
        var token = await ValidateTokenAsync(proof.Credentials.GetValueOrDefault("idToken"), clientId, cancellation);
        if (token == null || Claim(token, "nonce") != proof.Nonce ||
            Claim(token, "azp") is { } party && party != clientId) return null;
        return ProfileFrom(token);
    }
}
