using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Auth;
using Syndicator.Data.Models;
using Syndicator.Services;
using Syndicator.Services.Security;

namespace Syndicator.Backend;

// Only key-authenticated delivery is independent of the reader cookie and CSRF token.
[AttributeUsage(AttributeTargets.Method)]
internal sealed class WebhookDeliveryAttribute : Attribute;

[ApiController]
[Route("api/webhooks")]
[Authorize(Policy = AuthorizationPolicies.UserRequired)]
public sealed class WebhooksController(SyndicatorContext db, IServiceScopeFactory scopes, TimeProvider clock, ReaderEvents events) : ControllerBase
{
    private const int KeyBytes = 32;
    private const string Prefix = "Bearer ";

    private const string UrlHashPrefix = "url:";
    private static readonly object UrlCredential = new();

    public record CreateWebhook(string Name, bool SecretUrl = true);
    public record RotateWebhook(bool? SecretUrl);

    // Strip the credential before routing, model binding and downstream request logging.
    internal static Task StripSecret(HttpContext context, RequestDelegate next)
    {
        var request = context.Request;
        if (request.Path.StartsWithSegments("/api/webhooks", out var rest))
        {
            var parts = rest.Value!.TrimEnd('/').Split('/');
            if (parts.Length == 3 && int.TryParse(parts[1], out var id) && parts[2].Length == KeyBytes * 2)
            {
                context.Items[UrlCredential] = UrlHashPrefix + Hash(parts[2]);
                request.Path = $"/api/webhooks/{id}";
                context.Features.GetRequiredFeature<IHttpRequestFeature>().RawTarget = request.Path + request.QueryString;
            }
        }
        return next(context);
    }

    [HttpPost]
    public Task<IActionResult> Create(CreateWebhook request, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
            return Task.FromResult<IActionResult>(BadRequest());
        var feed = new Feed { Name = request.Name.Trim() };
        db.Feeds.Add(feed);
        return IssueKey(feed, request.SecretUrl, token);
    }

    [HttpPost("{id:int}/rotate")]
    public async Task<IActionResult> Rotate(int id, CancellationToken token,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RotateWebhook? request = null)
    {
        var feed = await db.Feeds.SingleOrDefaultAsync(f => f.FeedId == id && f.WebhookKeyHash != null, token);
        if (feed == null) return NotFound();
        var secretUrl = request?.SecretUrl ?? feed.WebhookKeyHash!.StartsWith(UrlHashPrefix, StringComparison.Ordinal);
        return await IssueKey(feed, secretUrl, token);
    }

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private async Task<IActionResult> IssueKey(Feed feed, bool secretUrl, CancellationToken token)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyBytes));
        // Unprefixed hashes remain header-only, including those issued before URL support.
        feed.WebhookKeyHash = (secretUrl ? UrlHashPrefix : "") + Hash(key);
        await db.SaveChangesAsync(token);
        return Ok(new { id = feed.FeedId, key, secretUrl });
    }

    [AllowAnonymous, WebhookDelivery, HttpPost("{id:int}"), RequestSizeLimit(65536)]
    public async Task<IActionResult> Deliver(int id, [FromBody] JsonElement payload, CancellationToken token)
    {
        string hash;
        if (HttpContext.Items[UrlCredential] is string urlHash)
        {
            if (Request.Headers.ContainsKey("Authorization")) return Unauthorized();
            hash = urlHash;
        }
        else
        {
            var header = Request.Headers.Authorization.ToString();
            if (header.Length != Prefix.Length + KeyBytes * 2 || !header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                return Unauthorized();
            hash = Hash(header[Prefix.Length..]);
        }
        // Discover only the owner, then recheck the key and account in an owner-scoped transaction.
        var owner = await db.Feeds.IgnoreQueryFilters().Where(f => f.FeedId == id && !f.Disabled && f.WebhookKeyHash == hash)
            .Select(f => f.OwnedBy).SingleOrDefaultAsync(token);
        if (owner == null) return Unauthorized();
        var message = WebhookMessage.Parse(payload);
        if (message == null) return BadRequest("Expected a title, text or readable Adaptive Card.");

        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<WorkerOwner>().UserId = owner;
        var writer = scope.ServiceProvider.GetRequiredService<SyndicatorContext>();
        await using var transaction = await writer.Database.BeginTransactionAsync(token);
        if (!await writer.Feeds.AnyAsync(f => f.FeedId == id && !f.Disabled && f.WebhookKeyHash == hash &&
            writer.Accounts.Any(a => a.Id == f.OwnedBy && a.Status == AccountStatus.Active), token))
            return Unauthorized();
        var now = clock.GetUtcNow().UtcDateTime;
        var item = writer.Items.Add(new Item
        {
            FeedId = id, UniqueId = Guid.NewGuid().ToString(), Unread = true,
            Datetime = now, UpdateTime = now, Title = message.Title, Content = message.Html
        });
        await writer.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        events.Publish(owner, new Arrivals(item.Entity.ItemId, 1));
        return NoContent();
    }
}
