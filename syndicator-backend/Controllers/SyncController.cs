using LinqKit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Syndicator.Backend.Extensions;
using Syndicator.Backend.Security;
using Syndicator.Backend.Services;
using Syndicator.Functions.Sync;
using Syndicator.Models.DTO;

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
        private readonly ISyncService _syncService;
        private readonly SyndicatorContext _context;
        private readonly UserService _userService;

        public SyncController(ISyncService syncService, SyndicatorContext context, UserService userService)
        {
            _context = context;
            _syncService = syncService;
            _userService = userService;
        }

        /// <summary>
        /// Updates all known feeds
        /// </summary>
        [HttpPut]
        public async Task<IEnumerable<SyncStatus>> SyncAll()
        {
            var statuses = await Task.WhenAll(_userService
                .Owned(_context.Feeds)
                .AsExpandable()
                .Select(f => Converters.FeedToDto(false).Invoke(f))
                .ToList()
                .Select(f => _syncService.SyncFeed(f)));

            _context.SaveChanges();

            return statuses;
        }

        /// <summary>
        /// Update the feed by ID
        /// </summary>
        /// <param name="feedId"></param>
        /// <exception cref="NotImplementedException"></exception>
        [HttpPut("feed/{id}")]
        public async Task<SyncStatus> SyncFeed(int feedId)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Update all feeds for a given user
        /// </summary>
        /// <param name="userId"></param>
        [HttpPut("user/{id}")]
        [Authorize(Policy = AuthorizationPolicies.AdministratorRequired)]
        public async Task SyncUser(int userId)
        {
            throw new NotImplementedException();
        }
    }
}
