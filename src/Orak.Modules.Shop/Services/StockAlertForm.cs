using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>Notes who wants to hear when a size or colour is back (SHOP.md §12, F-SHP-55).</summary>
public sealed class StockAlertForm(
    OrakDbContext db,
    ITenantContext tenantContext,
    TenantModules modules,
    IClientIpHashProvider clientIp,
    IOptions<RateLimitOptions> limits,
    TimeProvider clock)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    /// <summary>Anybody can type a number, and each alert ends in a message to it.</summary>
    internal const int MaxPerMobile = 10;

    /// <summary>Many visitors share the address of their mobile carrier.</summary>
    internal const int MaxPerDayPerAddress = 30;

    /// <summary>What a page says about a form that was open for too long.</summary>
    public static Error Expired => ShopErrors.StockAlertExpired;

    /// <returns>
    /// Also a success when this number waits for it already: the page does not tell what a number has asked for.
    /// </returns>
    public async Task<Result> SubmitAsync(StockAlertInput input, CancellationToken ct)
    {
        if (!modules.Has(VerticalModule.Clothing))
        {
            return Result.Failure(ShopErrors.ProductNotFound);
        }

        var errors = new Dictionary<string, Error>();
        var isKnown = input.VariantId is { } id && await SoldOut(db).AnyAsync(v => v.Id == id, ct);
        if (!isKnown)
        {
            errors[nameof(input.VariantId)] = ShopErrors.StockAlertChoiceRequired;
        }

        if (!MobileNumber.TryNormalize(input.Mobile, out var mobile))
        {
            errors[nameof(input.Mobile)] = ShopErrors.CheckoutMobileInvalid;
        }

        if (errors.Count > 0)
        {
            return Result.Failure(CheckoutValidator.Join(errors));
        }

        // One after the other, or those that come at the same moment would not see each other in the limits.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await TryEnterAsync(ct))
        {
            return Result.Failure(ShopErrors.TooManyStockAlerts);
        }

        var alerts = db.Set<StockAlert>();
        if (await alerts.AnyAsync(a => a.VariantId == input.VariantId && a.Mobile == mobile, ct))
        {
            return Result.Success();
        }

        var (now, address) = (clock.GetUtcNow(), clientIp.GetIpHash());
        var (yesterday, lastHour) = (now.AddDays(-1), now.AddHours(-1));
        if (await alerts.CountAsync(a => a.Mobile == mobile, ct) >= MaxPerMobile
            || await alerts.CountAsync(a => a.CreatedAt > lastHour, ct) >= limits.Value.FormsPerHourPerTenant
            || (address is not null && await alerts.CountAsync(a => a.CreatedAt > yesterday && a.IpHash == address, ct) >= MaxPerDayPerAddress))
        {
            return Result.Failure(ShopErrors.TooManyStockAlerts);
        }

        db.Add(new StockAlert(input.VariantId!.Value, mobile, address));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>What visitors see but cannot buy. Sewing to measure is not among it: nobody waits for one size there.</summary>
    private static IQueryable<ShopProductVariant> SoldOut(OrakDbContext db) =>
        from v in db.Set<ShopProductVariant>()
        join p in ShopCatalogReader.Published(db) on v.ProductId equals p.Id
        where v.IsActive && v.SizeName != SizeNames.MadeToMeasure && v.StockQuantity < p.MinQuantity
            && !db.Set<ShopSettings>().Any(s => !s.OffersStockAlerts)
        select v;

    /// <summary>Waits for the others of this shop, but not for long. The end of the transaction lets the next one in.</summary>
    private async Task<bool> TryEnterAsync(CancellationToken ct)
    {
        var name = $"stock-alert:{tenantContext.TenantId:N}";
        var answers = await db.Database.SqlQuery<int>($"""
            DECLARE @answer int;
            EXEC @answer = sp_getapplock @Resource = {name}, @LockMode = 'Exclusive', @LockTimeout = 5000;
            SELECT @answer AS Value;
            """).ToListAsync(ct);
        return answers.Single() >= 0;
    }
}
