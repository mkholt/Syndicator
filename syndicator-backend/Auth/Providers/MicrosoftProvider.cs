namespace Syndicator.Backend;

internal sealed class MicrosoftProvider(ISigningKeys keys, string tenantId, string clientId, string apiClientId)
    : JwtProvider(keys, $"https://login.microsoftonline.com/{tenantId}/v2.0")
{
    public static void Register(IServiceCollection services, IConfigurationSection section)
    {
        if (!section.Exists()) return;
        string Required(string name) => Guid.TryParse(section[name], out var id) && id != Guid.Empty
            ? id.ToString() : throw new InvalidOperationException($"Supply Microsoft {name} GUID.");
        var tenant = Required("TenantId");
        var client = Required("ClientId");
        var api = Required("ApiClientId");
        if (client == api) throw new InvalidOperationException("Use separate Microsoft SPA and API registrations.");
        services.AddSingleton<IIdentityProvider>(sp => new MicrosoftProvider(sp.GetRequiredService<ISigningKeys>(), tenant, client, api));
    }

    public override string Id => "Microsoft";
    public override object BrowserSettings => new { clientId, tenantId, scope = $"api://{apiClientId}/access_as_user" };

    public override async Task<Profile?> ValidateAsync(LoginProof proof, CancellationToken cancellation)
    {
        // Access tokens authorize our API but don't carry the login nonce. Require the matching
        // nonce-bound ID token as well. 'sub' is pairwise per app; compare tenant + object ID.
        var id = await ValidateTokenAsync(proof.Credentials.GetValueOrDefault("idToken"), clientId, cancellation);
        if (id == null || Claim(id, "nonce") != proof.Nonce || Claim(id, "tid") != tenantId ||
            !Guid.TryParse(Claim(id, "oid"), out var oid) || oid == Guid.Empty) return null;
        var access = await ValidateTokenAsync(proof.Credentials.GetValueOrDefault("accessToken"), apiClientId, cancellation);
        if (access == null || Claim(access, "ver") != "2.0" || Claim(access, "tid") != tenantId ||
            Claim(access, "oid") != oid.ToString() || Claim(access, "azp") != clientId ||
            Claim(access, "scp")?.Split(' ').Contains("access_as_user") != true) return null;
        return ProfileFrom(id);
    }
}
