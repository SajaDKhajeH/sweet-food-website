using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Services;

/// <summary>Who may review what (PRODUCT-REVIEWS-PLAN.md §3), for the forms and the invitations alike.</summary>
internal static class ReviewRules
{
    /// <summary>Not every shop notes that a parcel was delivered.</summary>
    public static readonly TimeSpan ArrivesWithin = TimeSpan.FromDays(7);

    // More than any language puts on a letter.
    private const int MaxMarks = 4;

    private const int ZeroWidthNonJoiner = 0x200C;
    private const int ZeroWidthJoiner = 0x200D;

    /// <summary>The orders whose goods the buyer has, in a shop that wants reviews.</summary>
    public static IQueryable<Order> Arrived(OrakDbContext db, DateTimeOffset now)
    {
        var sentBefore = now - ArrivesWithin;
        return db.Set<Order>().AsNoTracking().Where(o => o.Mobile != ""
            && (o.Status == OrderStatus.Delivered
                || (o.Status == OrderStatus.Shipped
                    && db.Set<OrderEvent>().Any(e => e.OrderId == o.Id && e.Kind == OrderEventKind.Shipped && e.CreatedAt <= sentBefore)))
            && !db.Set<ShopSettings>().Any(s => !s.OffersReviews));
    }

    /// <summary>
    /// What strangers will read: with one empty line in a row at most, and without characters that turn the text around them,
    /// cannot be seen or are drawn over the lines beside them (SR-19). The joiners that Persian and emojis need stay.
    /// </summary>
    /// <returns>Null when nothing of it can be seen.</returns>
    public static string? Clean(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var clean = new StringBuilder(text.Length);
        var (breaks, marks, isSeen) = (0, 0, false);
        foreach (var rune in text.ReplaceLineEndings("\n").EnumerateRunes())
        {
            if (rune.Value == '\n')
            {
                breaks++;
                marks = 0;
                if (breaks <= 2)
                {
                    clean.Append('\n');
                }

                continue;
            }

            var category = Rune.GetUnicodeCategory(rune);
            marks = category is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark ? marks + 1 : 0;
            var isJoiner = rune.Value is ZeroWidthNonJoiner or ZeroWidthJoiner;
            if (marks > MaxMarks || IsBlankLetter(rune) || (category is UnicodeCategory.Control or UnicodeCategory.Format && !isJoiner))
            {
                continue;
            }

            clean.Append(rune);
            if (!isJoiner && marks == 0 && !Rune.IsWhiteSpace(rune))
            {
                (breaks, isSeen) = (0, true);
            }
        }

        return isSeen ? clean.ToString() : null;
    }

    // Letters by their category that are drawn as nothing: fillers of Korean, and the empty sign of Braille.
    private static bool IsBlankLetter(Rune rune) => rune.Value is 0x115F or 0x1160 or 0x2800 or 0x3164 or 0xFFA0;
}
