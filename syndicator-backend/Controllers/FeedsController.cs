using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Syndicator.Models.DTO;
using Syndicator.Backend.Extensions;
using Syndicator.Services.Security;
using Syndicator.Data;
using Syndicator.Services;

namespace Syndicator.Backend.Controllers;

/// <summary>
/// Interact with Feeds
/// </summary>
[Route("api/[controller]")]
[ApiController]
[Authorize(Policy = AuthorizationPolicies.UserRequired)]
[Produces("application/json")]
public class FeedsController(SyndicatorContext context, TagService tagService, ImageService imageService) : ControllerBase
{
    private IQueryable<Data.Models.Feed> Feeds => context.Feeds;
    private IQueryable<Data.Models.FeedStatus> FeedStatuses => context.FeedStatuses;

    // GET: api/<FeedController>
    /// <summary>
    /// Get a list of all feeds for the current user
    /// </summary>
    [HttpGet]
    public async Task<List<Feed>> GetFeeds()
    {
        var feeds = await FeedStatuses
            .OrderBy(f => f.Name)
            .ToListAsync();

        // The legacy status view joins labels with commas, which are legal in OPML labels.
        var labels = await Feeds.Select(f => new { f.FeedId, Names = f.Tags.Select(t => t.Name).ToList() })
            .ToDictionaryAsync(f => f.FeedId, f => f.Names);
        return feeds.ConvertAll(f =>
        {
            var dto = f.ToDto();
            dto.Tags = labels.GetValueOrDefault(f.FeedId) ?? [];
            return dto;
        });
    }

    // GET api/<FeedController>/5
    /// <summary>
    /// Get a specific feed by ID
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<Feed>> GetFeed(int id)
    {
        var feed = await FeedStatuses
            .FirstOrDefaultAsync(f => f.FeedId == id);

        if (feed is null) return NotFound();
        return feed.ToDto();
    }

    [HttpPost("import")]
    public async Task<ActionResult> Import(FeedCreate entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Name) || !Uri.TryCreate(entry.Url, UriKind.Absolute, out var url)
            || url.Scheme is not ("http" or "https") || entry.Tags.Count > 100
            || entry.Tags.Any(string.IsNullOrWhiteSpace)) return BadRequest();

        // Serialize lookup and insertion on SQLite, including retries after a lost response.
        await using var transaction = await context.Database.BeginTransactionAsync();
        var feed = await Feeds.Include(f => f.Tags).FirstOrDefaultAsync(f => f.URL == entry.Url);
        var created = feed == null;
        if (feed == null)
        {
            feed = new Data.Models.Feed { Name = entry.Name, URL = entry.Url };
            context.Feeds.Add(feed); // null NextCheckUtc makes it due for the worker
        }
        var missing = entry.Tags.Select(tagService.NormalizeTagName).Except(feed.Tags.Select(t => t.Name)).ToList();
        feed.Tags.AddRange(await tagService.GetTagsByName(missing, true));
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(new { created });
    }

    // POST api/<FeedController>
    /// <summary>
    /// Create a new feed and return the ID
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<Feed>> CreateFeed([FromBody] FeedCreate newFeed)
    {
        if (newFeed.Name is null) return BadRequest("Missing feed name");
        if (string.IsNullOrWhiteSpace(newFeed.Url)) return BadRequest("Missing feed URL");

        var feedEntity = new Data.Models.Feed
        {
            Name = newFeed.Name,
            URL = newFeed.Url,
            Tags = { await tagService.GetTagsByName(newFeed.Tags, true) }
        };

        context.Feeds.Add(feedEntity);
        await context.SaveChangesAsync();

        var created = await FeedStatuses.SingleAsync(f => f.FeedId == feedEntity.FeedId);
        return CreatedAtAction(nameof(GetFeed), new { id = feedEntity.FeedId }, created.ToDto());
    }

    /// <summary>
    /// Get the icon, if available, for a given feed
    /// </summary>
    /// <param name="id">The ID of the feed</param>
    /// <returns>The icon as an image file</returns>
    [HttpGet("{id}/icon")]
    public async Task<ActionResult<string>> GetFeedIcon(int id)
    {
        var feedIcon = await Feeds
            .Where(f => f.FeedId == id)
            .Select(f => f.Icon)
            .FirstOrDefaultAsync();

        if (feedIcon is null) return NotFound();
        var (contentType, image) = imageService.LoadImage(feedIcon);

        return File(image, contentType);
    }

    // PUT api/<FeedController>/5
    /// <summary>
    /// Update the feed by the ID with the provided information.
    /// Only changes provided data.
    /// </summary>
    [HttpPatch("{id}")]
    public async Task<ActionResult> UpdateFeed(int id, [FromBody] FeedCreate feedDiff)
    {
        var feed = await Feeds
            .Include(f => f.Tags)
            .FirstOrDefaultAsync(f => f.FeedId == id);
        if (feed is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(feedDiff.Name) && feed.Name != feedDiff.Name)
            feed.Name = feedDiff.Name;

        if (feed.WebhookKeyHash != null && !string.IsNullOrWhiteSpace(feedDiff.Url)) return BadRequest();
        if (!string.IsNullOrWhiteSpace(feedDiff.Url) && feed.URL != feedDiff.Url)
            feed.URL = feedDiff.Url;

        if (feedDiff.Tags is not null)
        {
            var existing = feed.Tags.ConvertAll(t => t.Name);
            var toAdd = feedDiff.Tags.Except(existing).ToList();
            var newTags = await tagService.GetTagsByName(toAdd, true);

            feed.Tags.RemoveAll(t => !feedDiff.Tags.Contains(t.Name));
            feed.Tags.AddRange(newTags);
        }

        await context.SaveChangesAsync();

        return NoContent();
    }

    // DELETE api/<FeedController>/5
    /// <summary>
    /// Delete the given feed and all related items
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteFeed(int id, [FromServices] ReaderEvents events)
    {
        var feed = await Feeds.FirstOrDefaultAsync(f => f.FeedId == id);
        if (feed is null) return NotFound();

        context.Remove(feed);
        await context.SaveChangesAsync();
        events.Publish(context.UserId!);

        return NoContent();
    }

    [HttpGet("{id}/items")]
    public async Task<ActionResult<ItemPage>> GetItems(int id, ItemFilter? filter = null,
        int limit = 50, string? cursor = null, string? search = null)
    {
        if (!await Feeds.AnyAsync(x => x.FeedId == id)) return NotFound();
        return await ItemPages.Read(context, filter, limit, cursor, search, feedId: id);
    }

    /// <summary>
    /// Add the given tag to the feed
    /// </summary>
    /// <returns>The new list of tags</returns>
    [HttpPut("{id}/tag")]
    public async Task<ActionResult<List<BaseTag>>> AddTag(int id, [FromBody] List<string> tags)
    {
        var feed = await Feeds.Include(f => f.Tags).FirstOrDefaultAsync(f => f.FeedId == id);
        if (feed is null)
        {
            return NotFound();
        }

        var foundTags = await tagService.GetTagsByName(tags, true);
        var tagsToAdd = foundTags.Where(t => !feed.Tags.Exists(ft => ft.Name == t.Name)).ToList();
        if (tagsToAdd.Count == 0)
        {
            return feed.Tags.ConvertAll(t => t.ToDto());
        }

        feed.Tags.AddRange(tagsToAdd);
        await context.SaveChangesAsync();

        return feed.Tags.ConvertAll(t => t.ToDto());
    }

    /// <summary>
    /// Remove the given tag from the feed
    /// </summary>
    /// <returns>The remaining tags</returns>
    [HttpDelete("{id}/tag")]
    public async Task<ActionResult<List<BaseTag>>> RemoveTag(int id, [FromBody] List<string> tags)
    {
        var feed = await Feeds.Include(f => f.Tags).FirstOrDefaultAsync(f => f.FeedId == id);
        if (feed is null)
        {
            return NotFound();
        }

        var trimmedTags = tags.ConvertAll(tagService.NormalizeTagName);
        feed.Tags.RemoveAll(t => trimmedTags.Contains(t.Name));
        await context.SaveChangesAsync();

        return feed.Tags.ConvertAll(t => t.ToDto());
    }
}
