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
        private readonly UserService _userService;

        private IQueryable<Data.Models.Item> Items => _userService.Owned(_context.Items);

        public ItemsController(SyndicatorContext context, UserService userService)
        {
            _context = context;
            _userService = userService;
        }

        // GET: api/Items
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Item>>> GetItems(ItemFilter? filter = null, int? count = null) =>
            await Items
                .AsExpandable()
                .Where(filter.ToPredicate())
                .OrderBy(i => i.Datetime)
                .Take(count ?? int.MaxValue)
                .Select(i => Converters.ItemToDto().Invoke(i)).ToListAsync();

        // GET: api/Items/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Item>> GetItem(int id) =>
            await Items
                .Where(i => i.ItemId == id)
                .AsExpandable()
                .Select(i => Converters.ItemToDto().Invoke(i))
                .FirstOrDefaultAsync() ?? (ActionResult<Item>)NotFound();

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

            switch (marker.Operation)
            {
                case ItemOperation.Star:
                case ItemOperation.Unstar:
                    item.Starred = marker.Operation == ItemOperation.Star;
                    break;
                case ItemOperation.Read:
                case ItemOperation.Unread:
                    item.Unread = marker.Operation == ItemOperation.Unread;
                    break;
            }

            await _context.SaveChangesAsync();

            return NoContent();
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
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
