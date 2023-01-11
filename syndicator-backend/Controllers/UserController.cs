using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web.Resource;
using syndicator_backend.Extensions;

namespace syndicator_backend.Controllers
{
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
        public ActionResult<DTO.User> WhoAmI()
        {
            return new DTO.User
            {
                Name = HttpContext?.User?.Name() ?? string.Empty,
                Username = HttpContext?.User.Username() ?? String.Empty
            };
        }
    }
}
