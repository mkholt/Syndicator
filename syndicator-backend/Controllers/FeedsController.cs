using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Syndicator.Models.DTO;
using LinqKit;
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

        return feeds.ConvertAll(f => f.ToDto());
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

    // POST api/<FeedController>
    /// <summary>
    /// Create a new feed and return the ID
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<Feed>> CreateFeed([FromBody] FeedCreate newFeed)
    {
        if (newFeed.Name is null) return BadRequest("Missing feed name");
        if (newFeed.Url is null) return BadRequest("Missing feed URL");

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

        if (!string.IsNullOrWhiteSpace(feedDiff.Url) && feed.URL != feedDiff.Url)
            feed.URL = feedDiff.Url;

        if (feedDiff.Tags is not null)
        {
            var existing = feed.Tags.ConvertAll(t => t.Name);
            var toAdd = feedDiff.Tags.Except(existing).ToList();
            var newTags = await tagService.GetTagsByName(toAdd, true);

            feed.Tags.RemoveAll(t => !feedDiff.Tags.Contains(t.Name));
            feed.Tags.AddRange(await tagService.GetTagsByName(feedDiff.Tags, true));
        }

        await context.SaveChangesAsync();

        return NoContent();
    }

    // DELETE api/<FeedController>/5
    /// <summary>
    /// Delete the given feed and all related items
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteFeed(int id)
    {
        var feed = await Feeds.FirstOrDefaultAsync(f => f.FeedId == id);
        if (feed is null) return NotFound();

        context.Remove(feed);
        await context.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>
    /// Get information about a feed by it's ID, and include the items in the response
    /// </summary>
    /// <param name="id"></param>
    /// <param name="filter"></param>
    /// <returns></returns>
    [HttpGet("{id}/items")]
    public async Task<ActionResult<Feed>> GetItems(int id, ItemFilter? filter) {
        var feedInfo = (await GetFeed(id)).Value;
        if (feedInfo is null) return NotFound();

        feedInfo.Items = await context.Items
            .Where(i => i.FeedId == id)
            .AsExpandable()
            .Where(filter.ToPredicate())
            .OrderBy(i => i.Datetime)
            .Select(i => i.ToDto())
            .ToListAsync();

        return feedInfo;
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
