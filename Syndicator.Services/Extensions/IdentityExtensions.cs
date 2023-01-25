using System.Security.Claims;

namespace Syndicator.Services.Extensions
{
    public static class IdentityExtensions
    {
        public static string? Username(this ClaimsPrincipal principal) => principal.Claim("preferred_username");

        public static string? Name(this ClaimsPrincipal principal) => principal.Claim("name");

        public static string? Claim(this ClaimsPrincipal principal, string claim) => principal.Claims?.FirstOrDefault(c => c.Type.Equals(claim, StringComparison.OrdinalIgnoreCase))?.Value;
    }
}
