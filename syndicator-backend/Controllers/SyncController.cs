using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Syndicator.Backend.Extensions;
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
        private readonly SyncService _syncService;
        private readonly SyndicatorContext _context;

        private IQueryable<Data.Models.Feed> Feeds => _context.Feeds;

        public SyncController(SyncService syncService, SyndicatorContext context)
        {
            _context = context;
            _syncService = syncService;
        }

        /// <summary>
        /// Updates all known feeds
        /// </summary>
        [HttpPut]
        public async Task<IEnumerable<SyncStatus>> SyncAll([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SyncOptions? syncOptions = null)
        {
            var results = new List<SyncStatus>();
            foreach (var feed in await Feeds.ToListAsync(HttpContext.RequestAborted))
                results.Add(await _syncService.SyncFeed(feed, syncOptions, HttpContext.RequestAborted));
            return results;
        }

        /// <summary>
        /// Update the feed by ID
        /// </summary>
        /// <param name="feedId"></param>
        /// <param name="syncOptions"></param>
        [HttpPut("feed/{feedId}")]
        public async Task<ActionResult<SyncStatus>> SyncFeed(int feedId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SyncOptions? syncOptions = null)
        {
            var feed = Feeds.Where(f => f.FeedId == feedId).FirstOrDefault();
            if (feed is null) return NotFound();

            return await _syncService.SyncFeed(feed, syncOptions);
        }
    }
}
