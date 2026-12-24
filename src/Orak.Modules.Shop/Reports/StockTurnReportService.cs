using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Reports;

/// <summary>What does not sell and what will be gone soon (CR-05). For the staff; the value in money only for the owner.</summary>
public sealed class StockTurnReportService(OrakDbContext db, IPermissionGuard guard, TimeProvider clock)
{
    /// <summary>What can be asked for.</summary>
    public static readonly IReadOnlyList<int> DayChoices = [30, 60, 90];

    private const int MinDaysForSale = 7;

    /// <param name="days">One of <see cref="DayChoices"/>; the first one for anything else.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<StockTurnReport>> GetAsync(int days, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<StockTurnReport>(denied.Error!);
        }

        days = DayChoices.Contains(days) ? days : DayChoices[0];
        var seesMoney = guard.IsAllowed(Permission.ViewSalesReports);
        var now = clock.GetUtcNow();
        var start = now.AddDays(-days);
        var stock = await (
            from v in db.Set<ShopProductVariant>().AsNoTracking()
            join p in db.Set<ShopProduct>() on v.ProductId equals p.Id
            where v.IsActive && v.StockQuantity > 0 && p.Status == PublishStatus.Published && v.SizeName != SizeNames.MadeToMeasure
            select new { v.Id, v.CreatedAt, ProductId = p.Id, p.Name, v.ColorName, v.SizeName, p.SaleUnit, v.StockQuantity, p.UnitPriceRial })
            .ToListAsync(ct);
        // The end is not included, and the database keeps no parts of a millisecond.
        var sold = (await SaleEntryReader.ReadAsync(db, start, now.AddSeconds(1), ct))
            .SelectMany(e => e.NetLines)
            .GroupBy(l => l.VariantId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

        List<StockTurnItem> selling = [];
        List<StockTurnItem> unsold = [];
        foreach (var colour in stock)
        {
            var quantity = Math.Max(0, sold.GetValueOrDefault(colour.Id));

            // A new one has not been for sale on all of these days. Less than a week says too little about the next ones.
            var daysForSale = Math.Clamp((now - colour.CreatedAt).TotalDays, MinDaysForSale, days);
            int? left = quantity == 0 ? null : (int)Math.Min(9999, Math.Floor(colour.StockQuantity / quantity * (decimal)daysForSale));
            var item = new StockTurnItem(
                colour.ProductId,
                colour.Name,
                colour.ColorName,
                colour.SizeName,
                colour.SaleUnit,
                colour.StockQuantity,
                quantity,
                left,
                seesMoney ? colour.StockQuantity * colour.UnitPriceRial / ShopProductValidator.RialPerToman : null);
            if (quantity > 0)
            {
                selling.Add(item);
            }
            else if (colour.CreatedAt <= start)
            {
                unsold.Add(item);
            }
        }

        return Result.Success(new StockTurnReport(
            days,
            [.. selling.OrderBy(i => i.DaysLeft).ThenBy(i => i.ProductName).ThenBy(i => i.ColorName)],
            [.. unsold.OrderByDescending(i => i.ValueToman).ThenByDescending(i => i.Stock).ThenBy(i => i.ProductName)],
            seesMoney ? unsold.Sum(i => i.ValueToman) : null));
    }
}
