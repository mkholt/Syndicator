using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Syndicator.Data;
using Syndicator.Models.DTO;
using Syndicator.Services;
using Syndicator.Services.Security;

namespace Syndicator.Backend.Controllers
{
    /// <summary>
    /// Methods for triggering sync of feeds
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Policy = AuthorizationPolicies.UserRequired)]
    [Produces("application/json")]
    public class SyncController : ControllerBase
    {
        private readonly RefreshCoordinator _refresh;
        private readonly SyndicatorContext _context;

        private IQueryable<Data.Models.Feed> Feeds => _context.Feeds.Where(f => f.WebhookKeyHash == null);

        public SyncController(RefreshCoordinator refresh, SyndicatorContext context)
        {
            _context = context;
            _refresh = refresh;
        }

        /// <summary>
        /// Updates all known feeds
        /// </summary>
        [HttpPut]
        public async Task<IEnumerable<SyncStatus>> SyncAll([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SyncOptions? syncOptions = null)
        {
            var token = HttpContext.RequestAborted;
            var ids = await Feeds.Select(f => f.FeedId).ToListAsync(token);
            return await _refresh.Batch(ids.Select(id => (_context.UserId!, id)), false, syncOptions, token);
        }

        /// <summary>
        /// Update the feed by ID
        /// </summary>
        /// <param name="feedId"></param>
        /// <param name="syncOptions"></param>
        [HttpPut("feed/{feedId}")]
        public async Task<ActionResult<SyncStatus>> SyncFeed(int feedId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SyncOptions? syncOptions = null)
        {
            var token = HttpContext.RequestAborted;
            if (!await Feeds.AnyAsync(f => f.FeedId == feedId, token)) return NotFound();
            return await _refresh.Run(_context.UserId!, feedId, false, syncOptions, token);
        }
    }
}
