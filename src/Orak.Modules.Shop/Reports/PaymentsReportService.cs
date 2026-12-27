using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Shop.Reports;

/// <summary>
/// The money that arrived and went back (CR-02), to compare with the account of the bank. For the tenant owner only
/// (SECURITY.md §3).
/// </summary>
public sealed class PaymentsReportService(OrakDbContext db, IPermissionGuard guard)
{
    private const decimal Rial = ShopProductValidator.RialPerToman;

    public async Task<Result<PaymentsReport>> GetAsync(ReportRange range, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewSalesReports) is { IsSuccess: false } denied)
        {
            return Result.Failure<PaymentsReport>(denied.Error!);
        }

        var (start, end) = (range.Start, range.End);
        var payments = db.Set<OrderPayment>().AsNoTracking().Where(p => p.Status == OrderPaymentStatus.Succeeded);
        var returns = db.Set<OrderReturn>().AsNoTracking().Where(r => r.AmountRial > r.OffRestRial);
        var orders = db.Set<Order>().AsNoTracking();

        var items = await (
            from p in payments
            where p.VerifiedAt >= start && p.VerifiedAt < end
            join o in orders on p.OrderId equals o.Id
            select new PaymentsReportItem(
                p.VerifiedAt!.Value, o.Id, o.ReferenceCode, o.FullName, p.Gateway, p.BankReference, p.AmountRial / Rial, false)).ToListAsync(ct);
        items.AddRange(await (
            from p in payments
            where p.RequiresRefund && p.RefundedAt >= start && p.RefundedAt < end
            join o in orders on p.OrderId equals o.Id
            select new PaymentsReportItem(
                p.RefundedAt!.Value,
                o.Id,
                o.ReferenceCode,
                o.FullName,
                p.Gateway,
                p.RefundReference,
                (p.RefundAmountRial ?? p.AmountRial) / Rial,
                true)).ToListAsync(ct));
        items.AddRange(await (
            from r in returns
            where r.RefundedAt >= start && r.RefundedAt < end
            join o in orders on r.OrderId equals o.Id
            select new PaymentsReportItem(
                r.RefundedAt!.Value, o.Id, o.ReferenceCode, o.FullName, string.Empty, r.RefundReference, (r.AmountRial - r.OffRestRial) / Rial, true))
            .ToListAsync(ct));

        var due = await (
            from p in payments
            where p.RequiresRefund && p.RefundedAt == null
            join o in orders on p.OrderId equals o.Id
            select new RefundDue(p.VerifiedAt!.Value, o.Id, o.ReferenceCode, o.FullName, (p.RefundAmountRial ?? p.AmountRial) / Rial))
            .ToListAsync(ct);
        due.AddRange(await (
            from r in returns
            where r.RefundedAt == null
            join o in orders on r.OrderId equals o.Id
            select new RefundDue(r.CreatedAt, o.Id, o.ReferenceCode, o.FullName, (r.AmountRial - r.OffRestRial) / Rial)).ToListAsync(ct));

        return Result.Success(new PaymentsReport(
            range,
            [.. items.OrderByDescending(i => i.At).ThenBy(i => i.OrderId)],
            [
                .. items.GroupBy(i => TehranTime.DayOf(i.At)).OrderByDescending(g => g.Key).Select(g => new PaymentsReportDay(
                    g.Key,
                    g.Count(i => !i.IsRefund),
                    g.Where(i => !i.IsRefund).Sum(i => i.AmountToman),
                    g.Where(i => i.IsRefund).Sum(i => i.AmountToman))),
            ],
            [
                .. items.Where(i => !i.IsRefund).GroupBy(i => MethodOf(i.Gateway))
                    .OrderBy(g => g.Key.Manual ?? 0).ThenBy(g => g.Key.Online)
                    .Select(g => new PaymentsReportMethod(g.Key.Manual, g.Key.Online, g.Count(), g.Sum(i => i.AmountToman))),
            ],
            [.. due.OrderBy(d => d.Since).ThenBy(d => d.OrderId)],
            await orders.Where(Order.IsRestDue).OrderBy(o => o.PaidAt).ThenBy(o => o.Id)
                .Select(o => new RestDue(o.PaidAt!.Value, o.Id, o.ReferenceCode, o.FullName, o.Status, o.RestRial / Rial))
                .ToListAsync(ct)));
    }

    private static (ManualPaymentMethod? Manual, OnlinePaymentMethod? Online) MethodOf(string gateway) =>
        Enum.TryParse<ManualPaymentMethod>(gateway, out var method) && Enum.IsDefined(method)
            ? (method, null)
            : (null, PaymentGateways.MethodOf(gateway));
}
