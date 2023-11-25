using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Syndicator.Models.DTO;
using LinqKit;
using Syndicator.Backend.Extensions;
using Syndicator.Services.Security;
using Syndicator.Data;
using Syndicator.Services;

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
        private readonly ImageService _imageService;

        private IQueryable<Data.Models.Feed> Feeds => _userService.Owned(_context.Feeds);

        public FeedsController(SyndicatorContext context, UserService userService, TagService tagService, ImageService imageService)
        {
            _context = context;
            _userService = userService;
            _tagService = tagService;
            _imageService = imageService;
        }

        // GET: api/<FeedController>
        [HttpGet]
        public async Task<List<Feed>> GetFeeds() => await Feeds
                .OrderBy(f => f.Name)
                .AsExpandable()
                .Select(f => Converters.FeedToDto().Invoke(f))
                .ToListAsync();

        // POST api/<FeedController>
        [HttpPost]
        public async Task<ActionResult<Feed>> CreateFeed([FromBody] FeedCreate newFeed)
        {
            if (newFeed.Name is null) return BadRequest("Missing feed name");
            if (newFeed.Url is null) return BadRequest("Missing feed URL");

            var ownerId = await _userService.GetUserId();
            if (ownerId is null) return BadRequest("Could not identify user id");

            var feedEntity = new Data.Models.Feed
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
                Converters.FeedToDto().Invoke(feedEntity));
        }

        // GET api/<FeedController>/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Feed>> GetFeed(int id)
        {
            var feed = await Feeds
                .AsExpandable()
                .Select(f => Converters.FeedToDto().Invoke(f))
                .FirstOrDefaultAsync(f => f.Id == id);

            return feed ?? (ActionResult<Feed>)NotFound();
        }

        [HttpGet("{id}/icon")]
        public async Task<ActionResult<string>> GetFeedIcon(int id)
        {
            var feed = await GetFeedById(id);
            if (feed?.Icon is null) return NotFound();
            var (contentType, image) = _imageService.LoadImage(feed.Icon);

            return File(image, contentType);
        }

        // PUT api/<FeedController>/5
        [HttpPatch("{id}")]
        public async Task<ActionResult> UpdateFeed(int id, [FromBody] FeedCreate feedDiff)
        {
            var feed = await GetFeedById(id);
            if (feed is null) return NotFound();

            if (!string.IsNullOrWhiteSpace(feedDiff.Name) && feed.Name != feedDiff.Name)
                feed.Name = feedDiff.Name;

            if (!string.IsNullOrWhiteSpace(feedDiff.Url) && feed.URL != feedDiff.Url)
                feed.URL = feedDiff.Url;

            if (feedDiff.Tags is not null)
            {
                var ownerId = await _userService.GetUserId();
                if (ownerId is null) return BadRequest("Could not identify user id");

                var existing = feed.Tags.ConvertAll(t => t.Name);

                var toAdd = feedDiff.Tags.Except(existing).ToList();

                var newTags = await _tagService.GetTagsByName(ownerId.Value, toAdd, true);

                feed.Tags.RemoveAll(t => !feedDiff.Tags.Contains(t.Name));
                feed.Tags.AddRange(await _tagService.GetTagsByName(ownerId.Value, feedDiff.Tags, true));
            }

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
        public async Task<ActionResult<Feed>> GetItems(int id, ItemFilter? filter) {
            var pred = filter.ToPredicate();

            var feed = await Feeds
                .AsExpandable()
                .Select(f => Converters.FeedToDtoWithItems(pred).Invoke(f))
                .FirstOrDefaultAsync(f => f.Id == id);

            return feed ?? (ActionResult<Feed>)NotFound();
        }

        [HttpPut("{id}/tag")]
        public async Task<ActionResult> AddTag(int id, [FromBody] List<string> tags)
        {
            var feed = await GetFeedById(id);
            if (feed is null)
            {
                return NotFound();
            }

            var ownerId = await _userService.GetUserId();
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

        private async Task<Data.Models.Feed?> GetFeedById(int id) =>
            await Feeds.Include(f => f.Tags).FirstOrDefaultAsync(f => f.FeedId == id);

        private bool FeedExists(int id) =>
            _context.Feeds.Any(e => e.FeedId == id);
    }
}
