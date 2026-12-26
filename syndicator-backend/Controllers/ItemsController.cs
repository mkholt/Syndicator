using LinqKit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Syndicator.Backend.Extensions;
using Syndicator.Data;
using Syndicator.Models.DTO;
using Syndicator.Services;
using Syndicator.Services.Security;

namespace Syndicator.Backend.Controllers
{
    /// <summary>
    /// Get and Update items
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [Authorize(Policy = AuthorizationPolicies.UserRequired)]
    [Produces("application/json")]
    public class ItemsController : ControllerBase
    {
        private readonly SyndicatorContext _context;
        private readonly ReaderEvents _events;

        private IQueryable<Data.Models.Item> Items => _context.Items;

        public ItemsController(SyndicatorContext context, ReaderEvents events)
        {
            _context = context;
            _events = events;
        }

        // GET: api/Items
        [HttpGet]
        public async Task<ActionResult<ItemPage>> GetItems(ItemFilter? filter = null,
            int limit = 50, string? cursor = null, string? search = null, int? feedId = null, int? tagId = null, int? startAt = null)
            => await ItemPages.Read(_context, filter, limit, cursor, search, feedId, tagId, startAt);

        // GET: api/Items/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Item>> GetItem(int id) =>
            await Items
                .Where(i => i.ItemId == id)
                .AsExpandable()
                .Select(i => Converters.ItemToDto().Invoke(i))
                .FirstOrDefaultAsync() ?? (ActionResult<Item>)NotFound();

        // Resolve notification text under the current reader session, not the long-lived SSE connection.
        [HttpGet("{id:int}/notice")]
        public async Task<IActionResult> GetNotice(int id, CancellationToken token)
        {
            var notice = await (from item in Items
                                join feed in _context.Feeds on item.FeedId equals feed.FeedId
                                where item.ItemId == id
                                select new { item.Title, FeedName = feed.Name }).SingleOrDefaultAsync(token);
            return notice == null ? NotFound() : Ok(notice);
        }

        [HttpPatch("{id}/mark")]
        public async Task<ActionResult> MarkItem(int id, [FromBody] ItemMarker marker)
        {
            var item = await Items
                .Where(i => i.ItemId == id)
                .FirstOrDefaultAsync();

            if (item is null)
            {
                return NotFound();
            }

            MarkItem(marker.Operation, item);

            if (await _context.SaveChangesAsync() > 0) _events.Publish(_context.UserId!);

            return NoContent();
        }

        [HttpPatch("mark")]
        public async Task<ActionResult> MarkItems([FromBody] BulkItemMarker marker)
        {
            var items = await Items
                .Where(i => marker.ItemIds.Contains(i.ItemId))
                .ToListAsync();

            foreach (var item in items)
            {
                MarkItem(marker.Operation, item);
            }

            if (await _context.SaveChangesAsync() > 0) _events.Publish(_context.UserId!);

            return NoContent();
        }

        private static void MarkItem(ItemOperation operation, Data.Models.Item item)
        {
            switch (operation)
            {
                case ItemOperation.Star:
                case ItemOperation.Unstar:
                    item.Starred = operation == ItemOperation.Star;
                    break;
                case ItemOperation.Read:
                case ItemOperation.Unread:
                    item.Unread = operation == ItemOperation.Unread;
                    break;
            }
        }

        // DELETE: api/Items/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteItem(int id)
        {
            var item = await Items
                .Where(i => i.ItemId == id)
                .FirstOrDefaultAsync();

            if (item is null)
            {
                return NotFound();
            }

            _context.Items.Remove(item);
            if (await _context.SaveChangesAsync() > 0) _events.Publish(_context.UserId!);

            return NoContent();
        }
    }
}
