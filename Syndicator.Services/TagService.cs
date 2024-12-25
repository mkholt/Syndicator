using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Models;
using System.Text.RegularExpressions;

namespace Syndicator.Services
{
    public partial class TagService(SyndicatorContext context)
    {
        public async Task<List<Tag>> GetTagsByName(List<string> names, bool createMissing = false)
        {
            var normalized = names.ConvertAll(NormalizeTagName);
            if (normalized.Count == 0)
            {
                return [];
            }

            var existing = await context.Tags.Where(t => normalized.Contains(t.Name)).ToListAsync();

            if (!createMissing)
            {
                return existing;
            }

            var found = existing.Select(e => e.Name);

            var missing = normalized.Except(found).Select(t => new Tag
            {
                Name = t
            });

            return [.. existing, .. missing];
        }

        public string NormalizeTagName(string tagName)
        {
            return MultiSpace().Replace(tagName.Trim(), " ");
        }

        public bool IsValidColor(string? inputColor)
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

        [GeneratedRegex("\\s+")]
        private static partial Regex MultiSpace();
    }
}
