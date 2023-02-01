using LinqKit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web.Resource;
using Syndicator.Backend.Extensions;
using Syndicator.Data;
using Syndicator.Models.DTO;
using Syndicator.Services;

namespace Syndicator.Backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [RequiredScope(RequiredScopesConfigurationKey = "AzureAd:Scopes")]
    [Produces("application/json")]
    public class TagsController : ControllerBase
    {
        private readonly SyndicatorContext _context;
        private readonly UserService _userService;
        private readonly TagService _tagService;

        private IQueryable<Data.Models.Tag> Tags => _userService.Owned(_context.Tags);

        public TagsController(SyndicatorContext context, UserService userService, TagService tagService)
        {
            _context = context;
            _userService = userService;
            _tagService = tagService;
        }

        // GET: api/Tags
        [HttpGet]
        public async Task<ActionResult<IEnumerable<BaseTag>>> GetTags()
        {
            return await Tags
                .AsExpandable()
                .Select(t => Converters.SimpleTagToDto().Invoke(t))
                .ToListAsync();
        }

        // GET: api/Tags/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Tag>> GetTag(int id)
        {
            var tag = await Tags
                .Where(t => t.Id == id)
                .AsExpandable()
                .Select(t => Converters.TagToDto().Invoke(t))
                .FirstOrDefaultAsync();

            return tag ?? (ActionResult<Tag>)NotFound();
        }

        [HttpGet("{id}/items")]
        public async Task<ActionResult<Tag>> GetItems(int id, ItemFilter? filter)
        {
            var itemSelector = filter.ToPredicate();
            var tag = await Tags
                        .Where(t => t.Id == id)
                        .AsExpandable()
                        .Select(t => Converters.TagToDtoWithItems(itemSelector).Invoke(t))
                        .FirstOrDefaultAsync();

            return tag ?? (ActionResult<Tag>)NotFound();
        }

        // PUT: api/Tags/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPatch("{id}")]
        public async Task<IActionResult> PutTag(int id, Tag tagDiff)
        {
            var tag = await Tags
                .Where(t => t.Id == id)
                .FirstOrDefaultAsync();

            if (tag is null)
            {
                return NotFound();
            }

            if (!string.IsNullOrWhiteSpace(tagDiff.Name) && tag.Name != tagDiff.Name)
                tag.Name = tagDiff.Name;

            if (!string.IsNullOrWhiteSpace(tagDiff.Color) && tag.Color != tagDiff.Color)
            {
                if (TagService.IsValidColor(tagDiff.Color))
                {
                    tag.Color = tagDiff.Color;
                }
                else
                {
                    return BadRequest($"Invalid tag color: {tagDiff.Color}");
                }
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException) when (!TagExists(id))
            {
                return NotFound();
            }

            return NoContent();
        }

        // POST: api/Tags
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<Tag>> PostTag(Tag tag, int? userId)
        {
            if (!TagService.IsValidColor(tag.Color))
            {
                return BadRequest($"Invalid tag color: {tag.Color}");
            }

            if (string.IsNullOrWhiteSpace(tag.Name))
            {
                return BadRequest("Missing required parameter Name");
            }

            if (string.IsNullOrWhiteSpace(tag.Color))
            {
                return BadRequest("Missing required parameter Color");
            }

            var ownerId = await _userService.GetUserId(userId);
            if (ownerId is null) return BadRequest("Could not identify user id");

            var tagEntity = new Data.Models.Tag
            {
                Name = tag.Name,
                UserId = ownerId.Value,
                Color = tag.Color
            };

            _context.Tags.Add(tagEntity);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetTag), new { id = tag.Id }, tag);
        }

        // DELETE: api/Tags/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTag(int id)
        {
            var tag = await Tags.Where(t => t.Id == id).FirstOrDefaultAsync();
            if (tag is null)
            {
                return NotFound();
            }

            _context.Tags.Remove(tag);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool TagExists(int id)
        {
            return _context.Tags.Any(e => e.Id == id);
        }
    }
}
