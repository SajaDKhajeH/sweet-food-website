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
    /// What strangers will read: with single line breaks at most doubled, and without characters that turn the text around
    /// them or cannot be seen. Those that Persian needs stay.
    /// </summary>
    public static string? Clean(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var clean = new StringBuilder(text.Length);
        var breaks = 0;
        foreach (var c in text.ReplaceLineEndings("\n"))
        {
            breaks = c == '\n' ? breaks + 1 : 0;
            if (breaks <= 2 && (c == '\n' || !(char.IsControl(c) || IsDirectional(c))))
            {
                clean.Append(c);
            }
        }

        return clean.ToString();
    }

    // Embeddings, overrides and isolates.
    private static bool IsDirectional(char c) => c is >= (char)0x202A and <= (char)0x202E or >= (char)0x2066 and <= (char)0x2069;
}
