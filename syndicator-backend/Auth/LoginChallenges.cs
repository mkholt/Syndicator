using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;

namespace Syndicator.Backend;

// Single-host deployment: restarting invalidates outstanding challenges, never revives them.
public sealed class LoginChallenges : IDisposable
{
    private readonly MemoryCache pending = new(new MemoryCacheOptions { SizeLimit = 10000 });
    private readonly object gate = new();
    private record Binding(string Csrf, string? Session, string Provider);
    private static Binding Bind(HttpContext http, string provider) => new(
        http.Request.Headers["X-CSRF"].ToString(), http.User.FindFirstValue(ReaderAuthentication.SessionId), provider);

    public string Start(HttpContext http, string provider)
    {
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        pending.Set(nonce, Bind(http, provider), new MemoryCacheEntryOptions
        {
            Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15)
        });
        return nonce;
    }

    public bool Consume(HttpContext http, string provider, string nonce)
    {
        if (nonce is not { Length: 64 }) return false;
        lock (gate)
        {
            if (!pending.TryGetValue<Binding>(nonce, out var binding) || binding != Bind(http, provider)) return false;
            pending.Remove(nonce);
            return true;
        }
    }

    public void Dispose() => pending.Dispose();
}
