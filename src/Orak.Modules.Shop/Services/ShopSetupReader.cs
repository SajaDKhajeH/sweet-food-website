using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// The setup checklist on the first page of the CMS (CMS-UX.md §3.2): read from the data, never stored. For the owner
/// only, because most of its steps are.
/// </summary>
public sealed class ShopSetupReader(OrakDbContext db, IPermissionGuard guard)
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
        return Result.Success(new ShopSetup(
            await ShopCatalogReader.Published(db).AnyAsync(ct),
            await db.Set<ShippingMethod>().AnyAsync(m => m.IsActive, ct),
            await OnlineOrdering.HasPagesAsync(db, ct),
            settings?.HasMerchantCode ?? false,
            settings?.IsOnlineOrderingEnabled ?? false));
    }
}
