using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Syndicator.Data.Models;

namespace Syndicator.Services;

public sealed record Download(byte[] Body, string? MediaType, string? Target, string? ETag, DateTimeOffset? Modified, bool Unchanged, Uri FinalUri);

public sealed class PublisherError(HttpStatusCode status, DateTimeOffset? retryAt, string detail = "")
    : Exception($"Publisher returned HTTP {(int)status}{detail}")
{
    public HttpStatusCode StatusCode => status;
    public DateTimeOffset? RetryAt => retryAt;
    public bool Transient => (int)status >= 500 || status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;
}

public sealed class FeedHttp(IHttpClientFactory clients, TimeProvider clock)
{
    // Validate the address actually connected to, not a separate DNS preflight.
    public static SocketsHttpHandler Handler() => new()
    {
        UseProxy = false, UseCookies = false, AllowAutoRedirect = false,
        ConnectCallback = async (context, token) =>
        {
            var endpoint = context.DnsEndPoint;
            var addresses = await Dns.GetHostAddressesAsync(endpoint.Host, token);
            var allowed = addresses.Where(Public).ToArray();
            if (allowed.Length == 0) throw new HttpRequestException("Disallowed destination");
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(allowed, endpoint.Port, token);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch { socket.Dispose(); throw; }
        }
    };

    private static bool Public(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        var b = ip.GetAddressBytes();
        if (b.Length == 16)
            return b[0] is >= 0x20 and <= 0x3f && !ip.IsIPv6Teredo && !ip.IsIPv6SiteLocal
                && b is not [0x20, 2, ..] and not [0x20, 1, 0xd, 0xb8, ..];
        return b is not [0 or 10 or 127 or >= 224, ..] and not [169, 254, ..]
            and not [172, >= 16 and <= 31, ..] and not [192, 168, ..] and not [100, >= 64 and <= 127, ..]
            and not [192, 0, 0 or 2, ..] and not [198, 18 or 19, ..]
            and not [198, 51, 100, ..] and not [203, 0, 113, ..];
    }

    // Sync errors are stored and displayed. Never copy publisher text, headers or URLs into them.
    private static string ForbiddenDetail(HttpResponseMessage response, bool redirected)
    {
        var detail = redirected ? " Forbidden after a redirect." : " Forbidden.";
        var headers = response.Headers;
        if (headers.TryGetValues("cf-mitigated", out var values) && values.Contains("challenge", StringComparer.OrdinalIgnoreCase))
            return detail + " Cloudflare requested a browser challenge.";
        if (headers.WwwAuthenticate.Count > 0)
            return detail + " The publisher requested authentication.";
        if (response.Content.Headers.ContentType?.MediaType?.Equals("text/html", StringComparison.OrdinalIgnoreCase) == true)
            detail += " The publisher returned HTML instead of a feed.";
        return detail + " No specific reason identified. Check that the feed is public and allows automated readers.";
    }

    public async Task<Download> Get(Uri uri, Feed? feed, CancellationToken token)
    {
        using var client = clients.CreateClient("feeds");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(feed == null ? TimeSpan.FromSeconds(4) : client.Timeout);
        var ct = deadline.Token;

        for (int hop = 0; hop <= 4; hop++)
        {
            if (!uri.IsAbsoluteUri || uri.Scheme is not ("http" or "https") || uri.UserInfo != "" || uri.IsLoopback
                || (IPAddress.TryParse(uri.IdnHost, out var ip) && !Public(ip)))
                throw new UriFormatException();
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            // Validators belong to the final resource, not the redirector or a new target.
            var target = hop == 0 ? null : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri)));
            if (feed != null && feed.ValidatorTarget == target)
            {
                if (EntityTagHeaderValue.TryParse(feed.ETag, out var tag)) request.Headers.IfNoneMatch.Add(tag);
                request.Headers.IfModifiedSince = feed.LastModified;
            }
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var headers = response.Headers;
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308 && headers.Location != null)
            {
                uri = new Uri(uri, headers.Location);
                continue;
            }
            var content = response.Content;
            var unchanged = response.StatusCode == HttpStatusCode.NotModified;
            if (!unchanged && response.StatusCode != HttpStatusCode.OK)
            {
                var retry = headers.RetryAfter;
                var detail = response.StatusCode == HttpStatusCode.Forbidden ? ForbiddenDetail(response, hop > 0) : "";
                throw new PublisherError(response.StatusCode, retry?.Date ?? clock.GetUtcNow() + retry?.Delta, detail);
            }
            if (!unchanged) await content.LoadIntoBufferAsync(feed == null ? 512 * 1024 : 10 * 1024 * 1024, ct);
            return new(unchanged ? [] : await content.ReadAsByteArrayAsync(ct), content.Headers.ContentType?.MediaType,
                target, headers.ETag?.ToString(), content.Headers.LastModified, unchanged, uri);
        }
        throw new HttpRequestException("Redirect limit exceeded");
    }
}
