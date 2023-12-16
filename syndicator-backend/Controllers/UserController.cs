using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web.Resource;
using Syndicator.Data.Auth;
using Syndicator.Models.DTO;

namespace Syndicator.Backend.Controllers
{
    /// <summary>
    /// Authentication related endpoints
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [RequiredScope(RequiredScopesConfigurationKey = "AzureAd:Scopes")]
    [Produces("application/json")]
    public class UserController : ControllerBase
    {
        private readonly IGetClaimsProvider userData;

        public UserController(IGetClaimsProvider userData)
        {
            this.userData = userData;
        }

        /// <summary>
        /// Get information about the currently logged on user
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        public ActionResult<User> WhoAmI()
        {
            return new User
            {
                UserId = userData.UserId ?? string.Empty,
                Name = userData.Name ?? string.Empty,
                Username = userData.Username ?? string.Empty,
            };
        }
    }
}
