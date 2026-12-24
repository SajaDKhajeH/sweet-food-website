using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Shop.Reports;

/// <summary>What the shop sold (CR-01). For the tenant owner only (SECURITY.md §3).</summary>
public sealed class SalesReportService(OrakDbContext db, IPermissionGuard guard, TimeProvider clock)
{
    /// <summary>A longer report has one bucket for each month.</summary>
    public const int MaxDailyDays = 62;

    public async Task<Result<SalesReport>> GetAsync(ReportRange range, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewSalesReports) is { IsSuccess: false } denied)
        {
            return Result.Failure<SalesReport>(denied.Error!);
        }

        var before = range.Before();
        var entries = await SaleEntryReader.ReadAsync(db, range.Start, range.End, ct);
        var earlier = await SaleEntryReader.ReadAsync(db, before.Start, before.End, ct);
        return Result.Success(new SalesReport(
            range,
            Sum(entries),
            before,
            Sum(earlier),
            Divide(range, entries),
            [
                .. entries.Where(e => !e.IsReturn).GroupBy(e => e.Order.Source).OrderBy(g => g.Key)
                    .Select(g => new SalesReportSource(g.Key, g.Count(), Toman(g.Sum(e => e.GoodsRial)))),
            ]));
    }

    /// <returns>Every line behind the numbers of the report, in the order of time.</returns>
    public async Task<Result<IReadOnlyList<SaleLine>>> ListLinesAsync(ReportRange range, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewSalesReports) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<SaleLine>>(denied.Error!);
        }

        var entries = await SaleEntryReader.ReadAsync(db, range.Start, range.End, ct);
        return Result.Success<IReadOnlyList<SaleLine>>(
        [
            .. entries.OrderBy(e => e.At).ThenBy(e => e.Order.ReferenceCode).SelectMany(e => e.NetLines.Where(l => l.Quantity != 0)
                .Select(l => new SaleLine(
                    e.At, e.Order.ReferenceCode, e.Order.Source, e.IsReturn, l.ProductName, l.ColorName, l.SizeName, l.Unit, l.Quantity, Toman(l.AmountRial)))),
        ]);
    }

    /// <returns>The net sale of today and of this month until now.</returns>
    public async Task<Result<(decimal TodayToman, decimal MonthToman)>> GetTotalsAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.ViewSalesReports) is { IsSuccess: false } denied)
        {
            return Result.Failure<(decimal, decimal)>(denied.Error!);
        }

        var today = TehranTime.DayOf(clock.GetUtcNow());
        var month = ReportRange.Of(ReportPeriod.ThisMonth, today);
        var entries = await SaleEntryReader.ReadAsync(db, month.Start, month.End, ct);
        return Result.Success((Sum(entries.Where(e => TehranTime.DayOf(e.At) == today)).NetToman, Sum(entries).NetToman));
    }

    private static SalesFigures Sum(IEnumerable<SaleEntry> all)
    {
        var entries = all.ToList();
        var sales = entries.Where(e => !e.IsReturn).ToList();
        return new SalesFigures(
            sales.Count,
            Toman(sales.Sum(e => e.GoodsRial)),
            Toman(entries.Where(e => e.IsReturn).Sum(e => e.GoodsRial)),
            Toman(entries.Sum(e => e.NetShippingRial)),
            Quantity(SaleUnit.Metre),
            Quantity(SaleUnit.Piece));

        decimal Quantity(SaleUnit unit) =>
            entries.SelectMany(e => e.NetLines).Where(l => l.Unit == unit).Sum(l => l.Quantity);
    }

    private static List<SalesBucket> Divide(ReportRange range, IReadOnlyList<SaleEntry> entries)
    {
        var days = entries.ToLookup(e => TehranTime.DayOf(e.At));
        var buckets = new List<SalesBucket>();
        for (var from = range.From; from <= range.To;)
        {
            var last = range.Days <= MaxDailyDays ? from : JalaliDate.AddMonths(JalaliDate.StartOfMonth(from), 1).AddDays(-1);
            var to = last < range.To ? last : range.To;
            var figures = Sum(Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).SelectMany(i => days[from.AddDays(i)]));
            buckets.Add(new SalesBucket(from, to, figures.Orders, figures.SalesToman, figures.ReturnedToman));
            from = to.AddDays(1);
        }

        return buckets;
    }

    private static decimal Toman(decimal rial) => rial / ShopProductValidator.RialPerToman;
}
