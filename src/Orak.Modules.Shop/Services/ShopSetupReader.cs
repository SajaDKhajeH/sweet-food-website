using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// The setup checklist on the first page of the CMS (CMS-UX.md §3.2): read from the data, never stored. For the owner
/// only, because most of its steps are.
/// </summary>
public sealed class ShopSetupReader(
    OrakDbContext db, IPermissionGuard guard, ISiteProfileReader profiles, IOwnerContactReader contacts)
{
    public async Task<Result<ShopSetup>> GetAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditShopSettings) is { IsSuccess: false } denied)
        {
            return Result.Failure<ShopSetup>(denied.Error!);
        }

        var settings = await db.Set<ShopSettings>().AsNoTracking()
            .Select(s => new { HasMerchantCode = s.GatewayCredentialsProtected != null, s.IsOnlineOrderingEnabled })
            .SingleOrDefaultAsync(ct);
        var pages = await db.Set<StorePage>().AsNoTracking()
            .Where(p => p.Slug == StorePageReader.TermsSlug || p.Slug == StorePageReader.ReturnsSlug)
            .Select(p => new { p.Slug, Page = new ShopSetupPage(p.Id, p.Status == PublishStatus.Published) })
            .ToListAsync(ct);
        var profile = await profiles.GetAsync(ct);
        var contact = await contacts.FindAsync(ct);
        return Result.Success(new ShopSetup(
            await ShopCatalogReader.PublishedCategories(db).AnyAsync(ct),
            await ShopCatalogReader.Published(db).AnyAsync(ct),
            await db.Set<ShippingMethod>().AnyAsync(m => m.IsActive, ct),
            PageAt(StorePageReader.TermsSlug),
            PageAt(StorePageReader.ReturnsSlug),
            settings?.HasMerchantCode ?? false,
            settings?.IsOnlineOrderingEnabled ?? false,
            (profile.Phone ?? profile.Mobile) is not null && profile.Address is not null,
            contact?.NotificationMobiles.Count > 0,
            profile.Logo is not null,
            await db.Set<Order>().AnyAsync(ct)));

        ShopSetupPage PageAt(string slug) => pages.Find(p => p.Slug == slug)?.Page ?? new ShopSetupPage(null, false);
    }
}
