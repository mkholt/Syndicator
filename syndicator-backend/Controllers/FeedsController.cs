using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web.Resource;
using Syndicator.Models.DTO;
using LinqKit;
using Syndicator.Backend.Extensions;
using Syndicator.Backend.Services;
using Syndicator.Backend.Security;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace Syndicator.Backend.Controllers
{
    /// <summary>
    /// Interact with Feeds
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Policy = AuthorizationPolicies.UserRequired)]
    [Produces("application/json")]
    public class FeedsController : ControllerBase
    {
        private readonly SyndicatorContext _context;
        private readonly UserService _userService;
        private readonly TagService _tagService;

        private IQueryable<Models.Feed> Feeds => _userService.Owned(_context.Feeds);

        public FeedsController(SyndicatorContext context, UserService userService, TagService tagService)
        {
            _context = context;
            _userService = userService;
            _tagService = tagService;
        }

        // GET: api/<FeedController>
        [HttpGet]
        public async Task<List<Feed>> GetFeeds() =>
            await Feeds
                .OrderBy(f => f.Name)
                .AsExpandable()
                .Select(f => Converters.FeedToDto(false).Invoke(f))
                .ToListAsync();

        // POST api/<FeedController>
        [HttpPost]
        public async Task<ActionResult<Feed>> CreateFeed([FromBody] Feed newFeed, int? userId)
        {
            var ownerId = await _userService.GetUserId(userId);
            if (ownerId is null) return BadRequest("Could not identify user id");

            var feedEntity = new Models.Feed
            {
                Name = newFeed.Name,
                URL = newFeed.Url,
                UserId = ownerId.Value,
                Tags = { await _tagService.GetTagsByName(ownerId.Value, newFeed.Tags, true) }
            };

            _context.Feeds.Add(feedEntity);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetFeed),
                new { id = feedEntity.FeedId },
                Converters.FeedToDto(true).Invoke(feedEntity));
        }

        // GET api/<FeedController>/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Feed>> GetFeed(int id)
        {
            var feed = await Feeds
                .AsExpandable()
                .Select(f => Converters.FeedToDto(true).Invoke(f))
                .FirstOrDefaultAsync(f => f.Id == id);

            return feed ?? (ActionResult<Feed>)NotFound();
        }

        // PUT api/<FeedController>/5
        [HttpPatch("{id}")]
        public async Task<ActionResult> UpdateFeed(int id, [FromBody] Feed feedDiff)
        {
            var feed = await GetFeedById(id);
            if (feed is null) return NotFound();

            if (!string.IsNullOrWhiteSpace(feedDiff.Name) && feed.Name != feedDiff.Name)
                feed.Name = feedDiff.Name;

            if (!string.IsNullOrWhiteSpace(feedDiff.Url) && feed.URL != feedDiff.Url)
                feed.URL = feedDiff.Url;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException) when (!FeedExists(id))
            {
                return NotFound();
            }

            return NoContent();
        }

        // DELETE api/<FeedController>/5
        [HttpDelete("{id}")]
        public async Task<ActionResult> DeleteFeed(int id)
        {
            var feed = await GetFeedById(id);
            if (feed is null) return NotFound();

            _context.Remove(feed);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [HttpGet("{id}/items")]
        public async Task<List<Item>> GetItems(int id, ItemFilter? filter) =>
            await _userService.Owned(_context.Items)
                .Where(i => i.FeedId == id)
                .Filter(filter)
                .AsExpandable()
                .Select(i => Converters.ItemToDto().Invoke(i))
                .ToListAsync();

        [HttpPost("{id}/items")]
        public async Task<ActionResult> CreateItems(int id, [FromBody] List<Item> items, int? userId)
        {
            var ownerId = await _userService.GetUserId(userId);
            if (ownerId is null) return BadRequest("Could not identify user id");

            var models = items.ConvertAll(i => new Models.Item
            {
                Title = i.Title,
                Content = i.Content,
                Thumbnail = i.Thumbnail,
                Icon = i.Icon,
                Unread = true,
                Starred = false,
                Link = i.Link,
                Author = i.Author,
                FeedId = id,
                UserId = ownerId.Value,
                UpdateTime = i.UpdateTime,
                Datetime = DateTime.Now,
            });

            await _context.Items.AddRangeAsync(models);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetItems),
                new { id }, models.Select(i => Converters.ItemToDto().Invoke(i)));
        }

        [HttpPut("{id}/tag")]
        public async Task<ActionResult> AddTag(int id, [FromBody] List<string> tags, int? userId)
        {
            var feed = await GetFeedById(id);
            if (feed is null)
            {
                return NotFound();
            }

            var ownerId = await _userService.GetUserId(userId);
            if (ownerId is null) return BadRequest("Could not identify user id");

            var foundTags = await _tagService.GetTagsByName(ownerId.Value, tags, true);
            var tagsToAdd = foundTags.Where(t => !feed.Tags.Exists(ft => ft.Name == t.Name)).ToList();
            if (tagsToAdd.Count == 0)
            {
                return NoContent();
            }

            feed.Tags.AddRange(tagsToAdd);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [HttpDelete("{id}/tag")]
        public async Task<ActionResult> RemoveTag(int id, [FromBody] List<string> tags)
        {
            var feed = await GetFeedById(id);
            if (feed is null)
            {
                return NotFound();
            }

            var trimmedTags = tags.ConvertAll(t => t.Trim());
            feed.Tags.RemoveAll(t => trimmedTags.Contains(t.Name));
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private async Task<Models.Feed?> GetFeedById(int id) =>
            await Feeds.Include(f => f.Tags).FirstOrDefaultAsync(f => f.FeedId == id);

        private bool FeedExists(int id) =>
            _context.Feeds.Any(e => e.FeedId == id);
    }
}
