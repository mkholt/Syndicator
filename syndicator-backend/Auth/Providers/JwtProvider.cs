using System.Collections.Concurrent;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Syndicator.Backend;

public interface ISigningKeys
{
    IConfigurationManager<OpenIdConnectConfiguration> For(string issuer);
}

internal sealed class DiscoveryKeys : ISigningKeys
{
    private readonly ConcurrentDictionary<string, ConfigurationManager<OpenIdConnectConfiguration>> managers = new();
    public IConfigurationManager<OpenIdConnectConfiguration> For(string issuer) => managers.GetOrAdd(issuer,
        url => new(url + "/.well-known/openid-configuration", new OpenIdConnectConfigurationRetriever()));
}

internal abstract class JwtProvider(ISigningKeys keys, string issuer) : IIdentityProvider
{
    public abstract string Id { get; }
    public abstract object BrowserSettings { get; }
    public abstract Task<Profile?> ValidateAsync(LoginProof proof, CancellationToken cancellation);

    protected async Task<JsonWebToken?> ValidateTokenAsync(string? token, string audience, CancellationToken cancellation)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 32768) return null;
        var manager = keys.For(issuer);
        var metadata = await manager.GetConfigurationAsync(cancellation);
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = audience,
            IgnoreTrailingSlashWhenValidatingAudience = false,
            IssuerSigningKeys = metadata.SigningKeys,
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ClockSkew = TimeSpan.FromMinutes(1)
        });
        if (result.Exception is SecurityTokenSignatureKeyNotFoundException) manager.RequestRefresh();
        return result.IsValid && result.SecurityToken is JsonWebToken jwt && !string.IsNullOrWhiteSpace(jwt.Subject)
            ? jwt : null;
    }

    protected static string? Claim(JsonWebToken token, string name) =>
        token.TryGetPayloadValue<string>(name, out var value) ? value : null;

    protected Profile ProfileFrom(JsonWebToken token) =>
        new(Id, issuer, token.Subject, Claim(token, "name"), Claim(token, "email"));
}
