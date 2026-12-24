using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Reports;

/// <summary>Which goods sell (CR-04). For the tenant owner only (SECURITY.md §3).</summary>
public sealed class BestSellersReportService(OrakDbContext db, IPermissionGuard guard)
{
    /// <param name="range">The days.</param>
    /// <param name="group">What a row is.</param>
    /// <param name="byQuantity">What sold most comes first, instead of what brought in most.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Everything that was sold and did not all come back.</returns>
    public async Task<Result<IReadOnlyList<BestSellersItem>>> GetAsync(
        ReportRange range, BestSellerGroup group, bool byQuantity, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewSalesReports) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<BestSellersItem>>(denied.Error!);
        }

        var entries = await SaleEntryReader.ReadAsync(db, range.Start, range.End, ct);

        // Of the newest sale first, because a name can have changed.
        var lines = entries.OrderByDescending(e => e.At).SelectMany(e => e.NetLines).ToList();
        var categories = group == BestSellerGroup.Category ? await ReadCategoriesAsync(ct) : [];
        var total = lines.Sum(l => l.AmountRial);
        var items = lines
            .Where(l => group != BestSellerGroup.Size || l.SizeName is not null)
            .GroupBy(l => group switch
            {
                BestSellerGroup.Category => categories[l.ProductId].Id,
                BestSellerGroup.Color => l.VariantId,
                BestSellerGroup.Size => (object)l.SizeName!,
                _ => l.ProductId,
            })
            .Select(g =>
            {
                var first = g.First();
                return new BestSellersItem(
                    group is BestSellerGroup.Category or BestSellerGroup.Size ? null : first.ProductId,
                    group switch
                    {
                        BestSellerGroup.Category => categories[first.ProductId].Name,
                        BestSellerGroup.Size => string.Empty,
                        _ => first.ProductName,
                    },
                    group == BestSellerGroup.Color ? first.ColorName : null,
                    group is BestSellerGroup.Color or BestSellerGroup.Size ? first.SizeName : null,
                    g.Where(l => l.Unit == SaleUnit.Metre).Sum(l => l.Quantity),
                    g.Where(l => l.Unit == SaleUnit.Piece).Sum(l => l.Quantity),
                    g.Sum(l => l.AmountRial) / ShopProductValidator.RialPerToman,
                    total <= 0 ? 0 : g.Sum(l => l.AmountRial) * 100 / total);
            })
            .Where(i => i.Metres > 0 || i.Pieces > 0);
        return Result.Success<IReadOnlyList<BestSellersItem>>(
            byQuantity
                ? [.. items.OrderByDescending(i => i.Metres + i.Pieces).ThenByDescending(i => i.AmountToman).ThenBy(i => i.Name)]
                : [.. items.OrderByDescending(i => i.AmountToman).ThenByDescending(i => i.Metres + i.Pieces).ThenBy(i => i.Name)]);
    }

    /// <summary>By product, as they are today: an order does not keep the category.</summary>
    private async Task<Dictionary<Guid, (Guid Id, string Name)>> ReadCategoriesAsync(CancellationToken ct) =>
        (await (
            from p in db.Set<ShopProduct>().AsNoTracking()
            join c in db.Set<ShopCategory>() on p.CategoryId equals c.Id
            select new { ProductId = p.Id, c.Id, c.Name }).ToListAsync(ct))
        .ToDictionary(p => p.ProductId, p => (p.Id, p.Name));
}
