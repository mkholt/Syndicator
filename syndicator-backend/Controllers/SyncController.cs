using LinqKit;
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
        private readonly UserService _userService;

        private IQueryable<Feed> Feeds => _userService
                .Owned(_context.Feeds)
                .AsExpandable()
                .Select(f => Converters.FeedToDto(false).Invoke(f));

        public SyncController(SyncService syncService, SyndicatorContext context, UserService userService)
        {
            _context = context;
            _syncService = syncService;
            _userService = userService;
        }

        /// <summary>
        /// Updates all known feeds
        /// </summary>
        [HttpPut]
        public async Task<IEnumerable<SyncStatus>> SyncAll([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SyncOptions? syncOptions = null) =>
            await Task.WhenAll(
                Feeds
                .ToList()
                .Select(f => _syncService.SyncFeed(f, syncOptions)));

        /// <summary>
        /// Update the feed by ID
        /// </summary>
        /// <param name="feedId"></param>
        /// <param name="syncOptions"></param>
        /// <exception cref="NotImplementedException"></exception>
        [HttpPut("feed/{feedId}")]
        public async Task<ActionResult<SyncStatus>> SyncFeed(int feedId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SyncOptions? syncOptions = null)
        {
            var feed = Feeds.Where(f => f.Id == feedId).FirstOrDefault();
            if (feed is null) return NotFound();

            return await _syncService.SyncFeed(feed, syncOptions);
        }
    }
}
