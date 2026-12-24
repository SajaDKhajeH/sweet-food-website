using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Reads what goes into a file (F-SHP-31) and notes who took it. For the tenant owner only: a file leaves the system
/// with the data of all buyers in it (SECURITY.md §3).
/// </summary>
public sealed class ShopExportService(
    OrakDbContext db, IPermissionGuard guard, OrderService orders, IAuditService audit)
{
    /// <summary>More does not fit into the memory of the server for a file; the newest come first.</summary>
    public const int MaxOrders = 10_000;

    /// <param name="filter">That of the list.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The newest first, at most <see cref="MaxOrders"/>.</returns>
    public async Task<Result<IReadOnlyList<ExportedOrder>>> ListOrdersAsync(OrderFilter filter, CancellationToken ct)
    {
        if (guard.Require(Permission.ExportData) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<ExportedOrder>>(denied.Error!);
        }

        const int rial = ShopProductValidator.RialPerToman;
        var found = await (await orders.FilterAsync(filter, ct))
            .OrderByDescending(o => o.CreatedAt).ThenBy(o => o.Id)
            .Take(MaxOrders)
            .AsSplitQuery()
            .Select(o => new ExportedOrder(
                new OrderItem(
                    o.Id,
                    o.ReferenceCode,
                    o.Status,
                    false,
                    false,
                    o.Source,
                    o.FullName,
                    o.City,
                    o.ShippingMethodName,
                    o.Lines.Count,
                    o.TotalRial / rial,
                    o.CreatedAt,
                    o.PaidAt != null && o.Status != OrderStatus.Cancelled ? o.RestRial / rial : 0),
                o.Mobile,
                o.Province,
                o.Address,
                o.PostalCode,
                o.PaidAt,
                o.ItemsTotalRial / rial,
                o.DiscountRial / rial,
                o.DiscountCode ?? o.CartDiscountName,
                o.ShippingPriceRial / rial,
                db.Set<OrderReturn>().Where(r => r.OrderId == o.Id).Sum(r => r.AmountRial) / rial,
                o.KeptRial / rial,
                o.TrackingCode,
                o.Lines.OrderBy(l => l.LineNumber)
                    .Select(l => new OrderDetailsLine(
                        l.VariantId, l.ProductName, l.ColorName, l.SizeName, l.SaleUnit, l.ListPriceRial / rial, l.UnitPriceRial / rial, l.Quantity, l.LineTotalRial / rial, l.Measures))
                    .ToList()))
            .ToListAsync(ct);
        return Result.Success<IReadOnlyList<ExportedOrder>>(found);
    }

    /// <returns>Every colour of every product that is not archived, also what visitors do not see.</returns>
    public async Task<Result<IReadOnlyList<ExportedStock>>> ListStockAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.ExportData) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<ExportedStock>>(denied.Error!);
        }

        var limit = await db.Set<ShopSettings>().Select(s => s.LowStockQuantity).SingleOrDefaultAsync(ct);
        return Result.Success<IReadOnlyList<ExportedStock>>(await (
            from v in db.Set<ShopProductVariant>().AsNoTracking()
            join p in db.Set<ShopProduct>() on v.ProductId equals p.Id
            join c in db.Set<ShopCategory>() on p.CategoryId equals c.Id
            where p.Status != PublishStatus.Archived
            orderby c.Name, p.Name, p.Id, v.SortOrder
            select new ExportedStock(
                p.Name,
                v.ColorName,
                v.SizeName,
                c.Name,
                p.Status,
                v.IsActive,
                p.SaleUnit,
                (p.UnitPriceRial + (v.SizeName == SizeNames.MadeToMeasure ? p.SewingExtraRial ?? 0 : 0)) / ShopProductValidator.RialPerToman,
                v.StockQuantity,
                p.LowStockQuantity ?? limit)).ToListAsync(ct));
    }

    /// <summary>Notes that a file was made, before it is handed out.</summary>
    /// <param name="kind">Which one.</param>
    /// <param name="rows">How much is in it.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> RecordAsync(string kind, int rows, CancellationToken ct)
    {
        if (guard.Require(Permission.ExportData) is { IsSuccess: false } denied)
        {
            return denied;
        }

        audit.Record(new AuditEntry(
            "Export.Downloaded",
            "Export",
            EntityId: null,
            new Dictionary<string, string> { ["file"] = kind, ["rows"] = rows.ToString(CultureInfo.InvariantCulture) }));
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
