using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Models;
using System.Text.RegularExpressions;

namespace Syndicator.Services
{
    public partial class TagService
    {
        private readonly SyndicatorContext _context;

        public TagService(SyndicatorContext context)
        {
            _context = context;
        }

        public async Task<List<Tag>> GetTagsByName(List<string> names, bool createMissing = false)
        {
            var trimmed = names.ConvertAll(n => n.Trim());
            if (trimmed.Count == 0)
            {
                return new();
            }

            var existing = await _context.Tags.Where(t => trimmed.Contains(t.Name)).ToListAsync();

            if (!createMissing)
            {
                return existing;
            }

            var found = existing.Select(e => e.Name);

            var missing = trimmed.Except(found).Select(t => new Tag
            {
                Name = t
            });

            return existing.Concat(missing).ToList();
        }

        public static bool IsValidColor(string? inputColor)
        {
            if (string.IsNullOrWhiteSpace(inputColor)) return false;

            //regex from http://stackoverflow.com/a/1636354/2343
            if (ColorMatcher().Match(inputColor).Success)
                return true;

            var result = System.Drawing.Color.FromName(inputColor);
            return result.IsKnownColor;
        }

        [GeneratedRegex("^#(?:[0-9a-fA-F]{3}){1,2}$")]
        private static partial Regex ColorMatcher();
    }
}
