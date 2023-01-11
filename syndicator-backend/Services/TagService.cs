using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace syndicator_backend.Services
{
    public class TagService
    {
        private readonly SyndicatorContext _context;
        private readonly UserService _userService;

        public TagService(SyndicatorContext context, UserService userService)
        {
            _context = context;
            _userService = userService;
        }

        public async Task<List<Models.Tag>> GetTagsByName(List<string> names, bool createMissing = false)
        {
            var trimmed = names.ConvertAll(n => n.Trim());
            if (trimmed.Count == 0)
            {
                return new();
            }

            var existing = await _userService.Owned(_context.Tags).Where(t => trimmed.Contains(t.Name)).ToListAsync();

            if (!createMissing)
            {
                return existing;
            }

            var found = existing.Select(e => e.Name);
            var userId = await _userService.GetUserId();

            var missing = trimmed.Except(found).Select(t => new Models.Tag
            {
                Name = t,
                UserId = userId
            });

            return existing.Concat(missing).ToList();
        }

        public static bool IsValidColor(string? inputColor)
        {
            if (inputColor is null) return false;

            //regex from http://stackoverflow.com/a/1636354/2343
            if (Regex.Match(inputColor, "^#(?:[0-9a-fA-F]{3}){1,2}$").Success)
                return true;

            var result = System.Drawing.Color.FromName(inputColor);
            return result.IsKnownColor;
        }
    }
}
