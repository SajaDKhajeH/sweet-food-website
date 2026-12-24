using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Reports;

/// <summary>What is left of every colour (CR-03). For the staff; its value in money only for the owner.</summary>
public sealed class StockReportService(OrakDbContext db, IPermissionGuard guard)
{
    public const int PageSize = 50;

    public const int MaxWaiting = 20;

    /// <param name="filter">What to show.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<StockReport>> GetAsync(StockReportFilter filter, int page, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<StockReport>(denied.Error!);
        }

        var seesMoney = guard.IsAllowed(Permission.ViewSalesReports);
        var limit = await LimitAsync(ct);
        var rows = Rows(filter.CategoryId, limit);
        var totals = await rows.GroupBy(r => r.Product.SaleUnit)
            .Select(g => new
            {
                Unit = g.Key,
                Count = g.Count(),
                SoldOut = g.Count(r => r.State == StockState.SoldOut),
                Low = g.Count(r => r.State == StockState.Low),

                // What can still be ordered to measure is not lying on a shelf.
                Stock = g.Sum(r => r.Variant.SizeName == SizeNames.MadeToMeasure ? 0 : r.Variant.StockQuantity),
                ValueRial = g.Sum(r => r.Variant.SizeName == SizeNames.MadeToMeasure ? 0 : r.Variant.StockQuantity * r.Product.UnitPriceRial),
            })
            .ToListAsync(ct);

        var shown = filter.State is { } state ? rows.Where(r => r.State == state) : rows;

        // A page far behind the last one is empty.
        var skip = (int)Math.Min((Math.Max(page, 1) - 1L) * PageSize, int.MaxValue);
        var items = await shown
            .OrderBy(r => r.Variant.StockQuantity).ThenBy(r => r.Product.Name).ThenBy(r => r.Variant.SortOrder).ThenBy(r => r.Variant.Id)
            .Skip(skip).Take(PageSize)
            .Select(r => new StockReportItem(
                r.Product.Id,
                r.Product.Name,
                r.Variant.ColorName,
                r.Variant.SizeName,
                r.CategoryName,
                r.Product.SaleUnit,
                r.Variant.StockQuantity,
                r.State,
                seesMoney && r.Variant.SizeName != SizeNames.MadeToMeasure
                    ? r.Variant.StockQuantity * r.Product.UnitPriceRial / ShopProductValidator.RialPerToman
                    : null))
            .ToListAsync(ct);
        var (all, soldOut, low) = (totals.Sum(t => t.Count), totals.Sum(t => t.SoldOut), totals.Sum(t => t.Low));
        return Result.Success(new StockReport(
            items,
            filter.State switch
            {
                StockState.SoldOut => soldOut,
                StockState.Low => low,
                StockState.Available => all - soldOut - low,
                _ => all,
            },
            soldOut,
            low,
            totals.Where(t => t.Unit == SaleUnit.Metre).Sum(t => t.Stock),
            totals.Where(t => t.Unit == SaleUnit.Piece).Sum(t => t.Stock),
            seesMoney ? totals.Sum(t => t.ValueRial) / ShopProductValidator.RialPerToman : null,
            await ListWaitingAsync(ct)));
    }

    /// <returns>Of how many colours little is left, but not nothing.</returns>
    public async Task<Result<int>> CountLowAsync(CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied
            ? Result.Failure<int>(denied.Error!)
            : Result.Success(await Rows(null, await LimitAsync(ct)).CountAsync(r => r.State == StockState.Low, ct));

    private async Task<IReadOnlyList<StockWaiting>> ListWaitingAsync(CancellationToken ct)
    {
        var waiting = await db.Set<StockAlert>().GroupBy(a => a.VariantId)
            .Select(g => new { VariantId = g.Key, People = g.Count(), Since = g.Min(a => a.CreatedAt) })
            .OrderByDescending(g => g.People).ThenBy(g => g.Since)
            .Take(MaxWaiting)
            .Join(db.Set<ShopProductVariant>(), g => g.VariantId, v => v.Id, (g, v) => new { g.People, g.Since, Variant = v })
            .Join(
                db.Set<ShopProduct>(),
                x => x.Variant.ProductId,
                p => p.Id,
                (x, p) => new StockWaiting(p.Id, p.Name, x.Variant.ColorName, x.Variant.SizeName, x.People, x.Since))
            .ToListAsync(ct);
        return [.. waiting.OrderByDescending(w => w.People).ThenBy(w => w.Since)];
    }

    private Task<decimal?> LimitAsync(CancellationToken ct) =>
        db.Set<ShopSettings>().Select(s => s.LowStockQuantity).SingleOrDefaultAsync(ct);

    private IQueryable<Row> Rows(Guid? categoryId, decimal? limit) =>
        from v in db.Set<ShopProductVariant>().AsNoTracking()
        join p in db.Set<ShopProduct>() on v.ProductId equals p.Id
        join c in db.Set<ShopCategory>() on p.CategoryId equals c.Id
        where v.IsActive && p.Status == PublishStatus.Published && (categoryId == null || c.Id == categoryId)
        select new Row
        {
            Variant = v,
            Product = p,
            CategoryName = c.Name,
            State = v.StockQuantity == 0 ? StockState.SoldOut
                : v.StockQuantity <= (p.LowStockQuantity ?? limit) ? StockState.Low
                : StockState.Available,
        };

    private sealed class Row
    {
        public required ShopProductVariant Variant { get; init; }

        public required ShopProduct Product { get; init; }

        public required string CategoryName { get; init; }

        public required StockState State { get; init; }
    }
}
