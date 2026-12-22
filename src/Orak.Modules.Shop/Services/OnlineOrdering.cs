using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// What a shop must have before it takes orders on the site, and must keep while it does (SHOP.md §3).
/// </summary>
internal static class OnlineOrdering
{
    private static readonly string[] PageSlugs = [StorePageReader.TermsSlug, StorePageReader.ReturnsSlug];

    /// <returns>What is missing, or null.</returns>
    public static async Task<Error?> FindMissingAsync(OrakDbContext db, ShopSettings settings, CancellationToken ct)
    {
        if (settings.GatewayCredentialsProtected is null)
        {
            return ShopErrors.OrderingNeedsGateway;
        }

        if (!await db.Set<ShippingMethod>().AnyAsync(m => m.IsActive, ct))
        {
            return ShopErrors.OrderingNeedsShipping;
        }

        return await HasPagesAsync(db, ct) ? null : ShopErrors.OrderingNeedsPages;
    }

    public static async Task<bool> HasPagesAsync(OrakDbContext db, CancellationToken ct) =>
        await db.Set<StorePage>().CountAsync(p => p.Status == PublishStatus.Published && PageSlugs.Contains(p.Slug), ct)
            == PageSlugs.Length;

    /// <summary>Whether the page is one of those, as it is now.</summary>
    public static bool IsPage(StorePage page) => page.Status == PublishStatus.Published && PageSlugs.Contains(page.Slug);

    /// <summary>Whether the shop takes orders and this is its only active shipping method.</summary>
    public static async Task<bool> NeedsAsync(OrakDbContext db, ShippingMethod method, CancellationToken ct) =>
        method.IsActive
        && await IsEnabledAsync(db, ct)
        && !await db.Set<ShippingMethod>().AnyAsync(m => m.IsActive && m.Id != method.Id, ct);

    public static Task<bool> IsEnabledAsync(OrakDbContext db, CancellationToken ct) =>
        db.Set<ShopSettings>().AnyAsync(s => s.IsOnlineOrderingEnabled, ct);
}
