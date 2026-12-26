using System.Threading.Channels;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Features;
using Syndicator.Data;

namespace Syndicator.Backend;

// The highest generated ID represents the most recent delivery across feeds.
public sealed record Arrivals(int ItemId, int Count)
{
    public Arrivals Merge(Arrivals other) => new(Math.Max(ItemId, other.ItemId), Count + other.Count);
}

// In-process invalidations, not a delivery log. SQLite is authoritative after every reconnect.
public sealed class ReaderEvents
{
    // Keep a single wakeup and a running total per tab, even for slow clients.
    private sealed class Listener
    {
        public readonly Channel<bool> Signal = Channel.CreateBounded<bool>(1);
        public Arrivals? Pending;
    }

    private readonly Dictionary<string, HashSet<Listener>> listeners = [];

    public void Publish(string owner, Arrivals? arrivals = null)
    {
        lock (listeners)
        {
            if (!listeners.TryGetValue(owner, out var channels)) return;
            foreach (var listener in channels)
            {
                if (arrivals != null) listener.Pending = listener.Pending?.Merge(arrivals) ?? arrivals;
                listener.Signal.Writer.TryWrite(true);
            }
        }
    }

    public async Task Stream(HttpContext http, SyndicatorContext db, IHostApplicationLifetime lifetime)
    {
        var owner = db.UserId;
        // EventSource cannot set the normal X-Reader header. Never subscribe using a client-supplied ID.
        if (owner == null || http.Request.Query["reader"] != owner)
        {
            http.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        var ticket = await http.AuthenticateAsync(ReaderAuthentication.Cookie);
        var expiry = ticket.Properties?.ExpiresUtc;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, lifetime.ApplicationStopping);
        var token = stop.Token;
        var listener = new Listener();
        lock (listeners)
        {
            if (!listeners.TryGetValue(owner, out var channels)) listeners[owner] = channels = [];
            channels.Add(listener);
        }
        try
        {
            var response = http.Response;
            response.ContentType = "text/event-stream";
            response.Headers["X-Accel-Buffering"] = "no";
            http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            await response.WriteAsync(": connected\n\n", token);
            await response.Body.FlushAsync(token);
            while (!token.IsCancellationRequested)
            {
                using var heartbeat = CancellationTokenSource.CreateLinkedTokenSource(token);
                heartbeat.CancelAfter(TimeSpan.FromSeconds(20));
                var frame = ": keep-alive\n\n";
                try
                {
                    await listener.Signal.Reader.ReadAsync(heartbeat.Token);
                    Arrivals? arrivals;
                    lock (listeners)
                    {
                        arrivals = listener.Pending;
                        listener.Pending = null;
                    }
                    var data = arrivals == null ? "changed" : JsonSerializer.Serialize(arrivals, JsonSerializerOptions.Web);
                    frame = $"data: {data}\n\n";
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested) { }

                if (expiry == null || expiry <= DateTimeOffset.UtcNow ||
                    !await ReaderAuthentication.IsCurrentAsync(db, http.User, token)) break;
                await response.WriteAsync(frame, token);
                await response.Body.FlushAsync(token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            lock (listeners)
            {
                var channels = listeners[owner];
                channels.Remove(listener);
                if (channels.Count == 0) listeners.Remove(owner);
            }
        }
    }
}
