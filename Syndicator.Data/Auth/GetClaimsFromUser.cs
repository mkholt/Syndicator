using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace Syndicator.Data.Auth
{
    public class GetClaimsFromUser : IGetClaimsProvider
    {
        public string? UserId { get; }

        public string? Username { get; }

        public string? Name { get; }

        public GetClaimsFromUser(IHttpContextAccessor accessor)
        {
            UserId = accessor.HttpContext?.User.Claims.SingleOrDefault(x => x.Type == "http://schemas.microsoft.com/identity/claims/objectidentifier")?.Value
                ?? accessor.HttpContext?.User.FindFirst("oid")?.Value;
            Name = accessor.HttpContext?.User?.Name() ?? string.Empty;
            Username = accessor.HttpContext?.User.Username() ?? string.Empty;
        }
    }
}
