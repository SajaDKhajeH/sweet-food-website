using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Reports;

/// <summary>Where the shop sells and how it sends (CR-07). For the tenant owner only (SECURITY.md §3).</summary>
public sealed class PlacesReportService(OrakDbContext db, IPermissionGuard guard)
{
    public async Task<Result<PlacesReport>> GetAsync(ReportRange range, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewSalesReports) is { IsSuccess: false } denied)
        {
            return Result.Failure<PlacesReport>(denied.Error!);
        }

        var entries = await SaleEntryReader.ReadAsync(db, range.Start, range.End, ct);
        return Result.Success(new PlacesReport(
            range,
            Group(entries, e => (e.Order.Province, null)),
            Group(entries, e => (e.Order.City, e.Order.Province)),
            Group(entries, e => (e.Order.ShippingMethodName, null)),
            entries.Sum(e => e.NetShippingRial) / ShopProductValidator.RialPerToman));
    }

    private static List<PlacesReportItem> Group(IEnumerable<SaleEntry> entries, Func<SaleEntry, (string Name, string? Region)> keyOf) =>
    [
        .. entries.GroupBy(keyOf)
            .Select(g => new PlacesReportItem(
                g.Key.Name,
                g.Key.Region,
                g.Count(e => !e.IsReturn),
                g.Sum(e => e.NetGoodsRial) / ShopProductValidator.RialPerToman,
                g.Sum(e => e.NetShippingRial) / ShopProductValidator.RialPerToman))
            .OrderByDescending(i => i.GoodsToman).ThenByDescending(i => i.Orders).ThenBy(i => i.Name),
    ];
}
