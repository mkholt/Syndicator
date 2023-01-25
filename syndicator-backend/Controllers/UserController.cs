using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web.Resource;
using Syndicator.Models.DTO;
using Syndicator.Services.Extensions;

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
        /// <summary>
        /// Get information about the currently logged on user
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        public ActionResult<User> WhoAmI()
        {
            return new User
            {
                Name = HttpContext?.User?.Name() ?? string.Empty,
                Username = HttpContext?.User.Username() ?? string.Empty
            };
        }
    }
}
