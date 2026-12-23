using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Shop.Services;

/// <summary>The orders of the shop, as its staff handles them (SHOP.md §4, §5).</summary>
public sealed class OrderService(
    OrakDbContext db,
    OrderReader reader,
    OrderMessages messages,
    IPermissionGuard guard,
    IAuditService audit,
    ICacheInvalidationPublisher cache,
    TimeProvider clock)
{
    public const int PageSize = 25;
    public const int TextMaxLength = 500;
    public const int TrackingCodeMaxLength = 50;

    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    private IQueryable<OrderPayment> RefundsDue =>
        db.Set<OrderPayment>().Where(p => p.RequiresRefund && p.RefundedAt == null);

    /// <param name="filter">What to show.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Orders that wait for a refund, then the others, each the newest first.</returns>
    public async Task<Result<OrderPage>> ListAsync(OrderFilter filter, int page, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<OrderPage>(denied.Error!);
        }

        var orders = db.Set<Order>().AsNoTracking();
        if (filter.Status is { } status)
        {
            orders = orders.Where(o => o.Status == status);
        }

        orders = filter.Queue switch
        {
            OrderQueue.NeedsAction => orders.Where(o => o.Status == OrderStatus.Paid || RefundsDue.Any(p => p.OrderId == o.Id)),
            OrderQueue.Preparing => orders.Where(o => o.Status == OrderStatus.Preparing),
            OrderQueue.Shipped => orders.Where(o => o.Status == OrderStatus.Shipped),
            _ => orders,
        };

        if (filter.Period != OrderPeriod.All)
        {
            var from = TehranTime.StartOf(TehranTime.DayOf(clock.GetUtcNow()).AddDays(1 - (int)filter.Period));
            orders = orders.Where(o => o.CreatedAt >= from);
        }

        var search = PersianText.Normalize(filter.Search);
        if (MobileNumber.TryNormalize(search, out var mobile))
        {
            orders = orders.Where(o => o.Mobile == mobile);
        }
        else if (search.Length > 0)
        {
            var code = search.ToUpperInvariant();
            orders = orders.Where(o => o.ReferenceCode.Contains(code));
        }

        var total = await orders.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        if (skip >= total)
        {
            return Result.Success(new OrderPage([], total));
        }

        var items = await orders
            .Select(o => new
            {
                Order = o,
                IsRefundDue = RefundsDue.Any(p => p.OrderId == o.Id),
                LineCount = o.Lines.Count,
            })
            .OrderByDescending(x => x.IsRefundDue).ThenByDescending(x => x.Order.CreatedAt).ThenBy(x => x.Order.Id)
            .Skip((int)skip).Take(PageSize)
            .Select(x => new OrderItem(
                x.Order.Id,
                x.Order.ReferenceCode,
                x.Order.Status,
                x.IsRefundDue,
                x.Order.FullName,
                x.Order.City,
                x.Order.ShippingMethodName,
                x.LineCount,
                x.Order.TotalRial / ShopProductValidator.RialPerToman,
                x.Order.CreatedAt))
            .ToListAsync(ct);
        return Result.Success(new OrderPage(items, total));
    }

    public async Task<Result<OrderCounts>> CountAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<OrderCounts>(denied.Error!);
        }

        var groups = await db.Set<Order>().AsNoTracking()
            .Select(o => new { o.Status, IsRefundDue = RefundsDue.Any(p => p.OrderId == o.Id) })
            .GroupBy(o => o)
            .Select(g => new { g.Key.Status, g.Key.IsRefundDue, Count = g.Count() })
            .ToListAsync(ct);
        return Result.Success(new OrderCounts(
            groups.Where(g => g.IsRefundDue || g.Status == OrderStatus.Paid).Sum(g => g.Count),
            Of(OrderStatus.Paid),
            Of(OrderStatus.Preparing),
            Of(OrderStatus.Shipped),
            groups.Where(g => g.IsRefundDue).Sum(g => g.Count),
            groups.Sum(g => g.Count)));

        int Of(OrderStatus status) => groups.Where(g => g.Status == status).Sum(g => g.Count);
    }

    /// <summary>Whether a visitor can order on the site now.</summary>
    public Task<bool> IsTakingOrdersAsync(CancellationToken ct) => OnlineOrdering.IsEnabledAsync(db, ct);

    public async Task<Result<OrderFile>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<OrderFile>(denied.Error!);
        }

        if (await db.Set<Order>().AsNoTracking().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct) is not { } order)
        {
            return Result.Failure<OrderFile>(ShopErrors.OrderNotFound);
        }

        var payments = await db.Set<OrderPayment>().AsNoTracking()
            .Where(p => p.OrderId == id && p.Status == OrderPaymentStatus.Succeeded)
            .OrderBy(p => p.VerifiedAt).ThenBy(p => p.Id)
            .Select(p => new OrderFilePayment(
                p.Id,
                p.Gateway,
                p.BankReference,
                p.AmountRial / ShopProductValidator.RialPerToman,
                p.VerifiedAt,
                p.RequiresRefund,
                p.RefundedAt,
                p.RefundReference,
                p.RefundNote))
            .ToListAsync(ct);
        return Result.Success(new OrderFile(
            order.Id,
            order.Mobile,
            order.PaidAt,
            await reader.DescribeAsync(order, ct),
            payments,
            order.NextStatus,
            order.CanBeCancelled));
    }

    /// <summary>Moves a paid order on by one step.</summary>
    /// <param name="id">Of the order.</param>
    /// <param name="to">The step the user saw; refused when the order is somewhere else by now.</param>
    /// <param name="trackingCode">
    /// Needed for <see cref="OrderStatus.Shipped"/> unless <paramref name="hasNoTrackingCode"/>, ignored otherwise.
    /// </param>
    /// <param name="ct">Cancels the operation.</param>
    /// <param name="hasNoTrackingCode">
    /// Said on purpose, for a delivery without one. The buyer then gets no message, because it is about the code.
    /// </param>
    public async Task<Result> AdvanceAsync(
        Guid id, OrderStatus to, string? trackingCode, CancellationToken ct, bool hasNoTrackingCode = false)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var tracking = to == OrderStatus.Shipped && !hasNoTrackingCode ? PersianText.Normalize(trackingCode) : null;
        if (tracking is not null && !IsTrackingCode(tracking))
        {
            return Result.Failure(ShopErrors.TrackingCodeInvalid.For(nameof(OrderDetails.TrackingCode)));
        }

        return await ChangeAsync(
            id,
            order => order.TryAdvance(to, tracking),
            order => new AuditEntry(
                "Order.StatusChanged",
                nameof(Order),
                id,
                new Dictionary<string, string> { ["code"] = order.ReferenceCode, ["status"] = to.ToString() }),
            sendsTrackingCode: tracking is not null,
            ct);
    }

    /// <summary>Corrects the tracking code of an order that is on its way, or adds the one that was missing.</summary>
    /// <param name="id">Of the order.</param>
    /// <param name="trackingCode">The right one.</param>
    /// <param name="notifyBuyer">Whether the buyer gets a message with it.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> CorrectTrackingCodeAsync(Guid id, string? trackingCode, bool notifyBuyer, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var tracking = PersianText.Normalize(trackingCode);
        if (!IsTrackingCode(tracking))
        {
            return Result.Failure(ShopErrors.TrackingCodeInvalid.For(nameof(OrderDetails.TrackingCode)));
        }

        return await ChangeAsync(
            id,
            order => order.TryCorrectTrackingCode(tracking),
            order => new AuditEntry(
                "Order.TrackingCodeCorrected",
                nameof(Order),
                id,
                new Dictionary<string, string>
                {
                    ["code"] = order.ReferenceCode,
                    ["notified"] = notifyBuyer.ToString(CultureInfo.InvariantCulture),
                }),
            sendsTrackingCode: notifyBuyer,
            ct);
    }

    /// <summary>
    /// Cancels an order that was not shipped and returns its stock. Money that arrived has to be refunded afterwards.
    /// </summary>
    public async Task<Result> CancelAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.CancelOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var wasPaid = false;
        var changed = await ChangeAsync(
            id,
            order =>
            {
                wasPaid = order.PaidAt is not null;
                return order.TryCancel();
            },
            order => new AuditEntry(
                "Order.Cancelled",
                nameof(Order),
                id,
                new Dictionary<string, string>
                {
                    ["code"] = order.ReferenceCode,
                    ["wasPaid"] = wasPaid.ToString(CultureInfo.InvariantCulture),
                }),
            sendsTrackingCode: false,
            ct);
        if (!changed.IsSuccess)
        {
            return changed;
        }

        // The order is ours from here on: a payment that arrives now finds it cancelled.
        var lines = await db.Set<OrderLine>().AsNoTracking().Where(l => l.OrderId == id).ToListAsync(ct);
        await StockReservation.ReturnAsync(db, cache, lines, ct);
        if (wasPaid)
        {
            var paid = await db.Set<OrderPayment>()
                .Where(p => p.OrderId == id && p.Status == OrderPaymentStatus.Succeeded && !p.RequiresRefund)
                .Select(p => p.Id)
                .SingleAsync(ct);
            await db.Set<OrderPayment>().Where(p => p.Id == paid)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.RequiresRefund, true), ct);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>Notes that the shop gave the money back, which happens outside this system.</summary>
    /// <param name="paymentId">Of the payment.</param>
    /// <param name="reference">Of the transfer; the buyer can be told.</param>
    /// <param name="note">For the staff.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> RecordRefundAsync(Guid paymentId, string? reference, string? note, CancellationToken ct)
    {
        if (guard.Require(Permission.CancelOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var (number, text) = (PersianText.Normalize(reference), PersianText.Normalize(note));
        if (!CatalogFields.IsVisible(number) || number.Length > TrackingCodeMaxLength)
        {
            return Result.Failure(ShopErrors.RefundReferenceInvalid.For(nameof(OrderFilePayment.RefundReference)));
        }

        if (text.Length > TextMaxLength)
        {
            return Result.Failure(ShopErrors.TextTooLong.For(nameof(OrderFilePayment.RefundNote)));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var recorded = await db.Set<OrderPayment>()
            .Where(p => p.Id == paymentId && p.RequiresRefund && p.RefundedAt == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.RefundedAt, clock.GetUtcNow())
                    .SetProperty(p => p.RefundReference, number)
                    .SetProperty(p => p.RefundNote, text.Length == 0 ? null : text),
                ct);
        if (recorded == 0)
        {
            return Result.Failure(ShopErrors.OrderConflict);
        }

        db.ChangeTracker.Clear();
        var orderId = await db.Set<OrderPayment>().Where(p => p.Id == paymentId).Select(p => p.OrderId).SingleAsync(ct);
        audit.Record(new AuditEntry(
            "OrderPayment.Refunded", nameof(OrderPayment), paymentId, await OrderCode.ForAuditAsync(db, orderId, ct)));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private static bool IsTrackingCode(string text) => CatalogFields.IsVisible(text) && text.Length <= TrackingCodeMaxLength;

    private async Task<Result> ChangeAsync(
        Guid id, Func<Order, bool> change, Func<Order, AuditEntry> describe, bool sendsTrackingCode, CancellationToken ct)
    {
        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        if (await db.Set<Order>().SingleOrDefaultAsync(o => o.Id == id, ct) is not { } order)
        {
            return Result.Failure(ShopErrors.OrderNotFound);
        }

        if (!change(order))
        {
            return Result.Failure(ShopErrors.OrderConflict);
        }

        audit.Record(describe(order));
        if (sendsTrackingCode)
        {
            await messages.AddShippedAsync(order, ct);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(ShopErrors.OrderConflict);
        }

        return Result.Success();
    }
}
