using LinqKit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web.Resource;
using Syndicator.Models.DTO;
using syndicator_backend.Extensions;
using syndicator_backend.Services;

namespace syndicator_backend.Controllers
{
    /// <summary>
    /// Get and Update items
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [RequiredScope(RequiredScopesConfigurationKey = "AzureAd:Scopes")]
    [Produces("application/json")]
    public class ItemsController : ControllerBase
    {
        private readonly SyndicatorContext _context;
        private readonly UserService _userService;

        private IQueryable<Models.Item> Items => _userService.Owned(_context.Items);

        public ItemsController(SyndicatorContext context, UserService userService)
        {
            _context = context;
            _userService = userService;
        }

        // GET: api/Items
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Item>>> GetItems(ItemFilter? filter = null)
        {
            return await Items
                .Filter(filter)
                .OrderBy(i => i.Datetime)
                .AsExpandable()
                .Select(i => Converters.ItemToDto().Invoke(i))
                .ToListAsync();
        }

        // GET: api/Items/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Item>> GetItem(int id)
        {
            var item = await Items
                .Where(i => i.ItemId == id)
                .AsExpandable()
                .Select(i => Converters.ItemToDto().Invoke(i))
                .FirstOrDefaultAsync();

            return item ?? (ActionResult<Item>)NotFound();
        }

        [HttpPatch("{id}/read")]
        public async Task<ActionResult> MarkAsRead(int id, [FromBody] bool isRead)
        {
            var item = await Items
                .Where(i => i.ItemId == id)
                .FirstOrDefaultAsync();

            if (item is null)
            {
                return NotFound();
            }

            item.Unread = !isRead;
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
