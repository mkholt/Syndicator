using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Syndicator.Backend.Extensions;
using Syndicator.Data;
using Syndicator.Models.DTO;
using System.Buffers.Binary;

namespace Syndicator.Backend.Controllers;

public record ItemPage(List<Item> Items, string? NextCursor);

internal static class ItemPages
{
    private static string Encode(Item item)
    {
        var bytes = new byte[12];
        BinaryPrimitives.WriteInt64BigEndian(bytes, item.Datetime.Ticks);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(8), item.ItemId);
        return WebEncoders.Base64UrlEncode(bytes);
    }

    public static async Task<ActionResult<ItemPage>> Read(SyndicatorContext db, ItemFilter? filter,
        int limit, string? cursor, string? search, int? feedId = null, int? tagId = null, int? startAt = null)
    {
        if (limit < 1) return new BadRequestObjectResult("Expected a positive limit");
        limit = Math.Min(100, limit);
        // All three sets retain the context's current-owner query filters.
        var query = db.Items.Filter(filter);
        if (feedId.HasValue) query = query.Where(i => i.FeedId == feedId);
        else query = query.Where(i => db.Feeds.Any(f => f.FeedId == i.FeedId && !f.Disabled));
        if (tagId.HasValue)
            query = query.Where(i => db.Feeds.Any(f => f.FeedId == i.FeedId && f.Tags.Any(t => t.Id == tagId)));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = "%" + search.Trim().Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";
            query = query.Where(i => EF.Functions.Like(i.Title, term, "!") || EF.Functions.Like(i.Author, term, "!"));
        }
        if (cursor != null)
        {
            if (cursor.Length != 16) return new BadRequestObjectResult("Invalid cursor");
            byte[] bytes;
            try { bytes = WebEncoders.Base64UrlDecode(cursor); }
            catch (FormatException) { return new BadRequestObjectResult("Invalid cursor"); }
            if (bytes.Length != 12 || WebEncoders.Base64UrlEncode(bytes) != cursor)
                return new BadRequestObjectResult("Invalid cursor");
            var ticks = BinaryPrimitives.ReadInt64BigEndian(bytes);
            var id = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(8));
            if (ticks < 0 || ticks > DateTime.MaxValue.Ticks || id <= 0)
                return new BadRequestObjectResult("Invalid cursor");
            var date = new DateTime(ticks);
            query = query.Where(i => i.Datetime > date || (i.Datetime == date && i.ItemId > id));
        }
        else if (startAt is int anchor)
        {
            // A notification may refer to an article far beyond the first loaded page.
            var date = await query.Where(i => i.ItemId == anchor).Select(i => (DateTime?)i.Datetime).SingleOrDefaultAsync();
            if (date == null) return new ItemPage([], null);
            query = query.Where(i => i.Datetime > date || (i.Datetime == date && i.ItemId >= anchor));
        }
        var rows = await query.OrderBy(i => i.Datetime).ThenBy(i => i.ItemId)
            .Take(limit + 1).Select(Converters.ItemToDto()).ToListAsync();
        if (rows.Count <= limit) return new ItemPage(rows, null);
        rows.RemoveAt(limit);
        return new ItemPage(rows, Encode(rows[^1]));
    }
}
