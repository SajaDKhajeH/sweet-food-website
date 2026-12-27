using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Persistence;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Shop.Services;

/// <summary>The orders of the shop, as its staff handles them (SHOP.md §4, §5).</summary>
public sealed class OrderService(
    OrakDbContext db,
    OrderReader reader,
    OrderMessages messages,
    IStaffNames staff,
    IPermissionGuard guard,
    IAuditService audit,
    ICacheInvalidationPublisher cache,
    PaymentGateways gateways,
    TimeProvider clock)
{
    public const int PageSize = 25;

    /// <summary>More parcels than somebody writes codes for in one go.</summary>
    public const int MaxToShip = 100;
    public const int TextMaxLength = 500;
    public const int TrackingCodeMaxLength = 50;

    private static readonly TimeSpan RestAskedEvery = TimeSpan.FromHours(1);

    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    private IQueryable<Guid> RefundsDue => db.Set<OrderPayment>()
        .Where(p => p.RequiresRefund && p.RefundedAt == null).Select(p => p.OrderId)
        .Concat(db.Set<OrderReturn>().Where(r => r.AmountRial > r.OffRestRial && r.RefundedAt == null).Select(r => r.OrderId));

    private IQueryable<Guid> RestDue => db.Set<Order>().Where(Order.IsRestDue).Select(o => o.Id);

    private IQueryable<Guid> UnclearPayments => db.Set<OrderPayment>()
        .Where(OrderPayment.IsUnclear).Select(p => p.OrderId);

    /// <summary>
    /// Those of <see cref="OrderQueue.NeedsAction"/>, maybe more than once. Put together from three short lists: with
    /// conditions that are joined by "or", the database looks at every order of the shop.
    /// </summary>
    private IQueryable<Guid> NeedingAction => db.Set<Order>()
        .Where(o => o.Status == OrderStatus.Paid).Select(o => o.Id)
        .Concat(RefundsDue).Concat(UnclearPayments);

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

        var orders = await FilterAsync(filter, ct);
        var total = await orders.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        if (skip >= total)
        {
            return Result.Success(new OrderPage([], total));
        }

        // Two lists after each other: one order for both would make the database sort every order of the shop.
        var first = orders.Where(o => RefundsDue.Contains(o.Id));
        var firstCount = await first.CountAsync(ct);
        var items = skip < firstCount ? await ItemsOf(Newest(first).Skip((int)skip).Take(PageSize)).ToListAsync(ct) : [];
        if (items.Count < PageSize)
        {
            var others = orders.Where(o => !RefundsDue.Contains(o.Id));
            items.AddRange(await ItemsOf(
                    Newest(others).Skip((int)Math.Max(0, skip - firstCount)).Take(PageSize - items.Count))
                .ToListAsync(ct));
        }

        return Result.Success(new OrderPage(items, total));
    }

    /// <returns>The newest orders, whatever is to be done about them.</returns>
    public async Task<Result<IReadOnlyList<OrderItem>>> ListLatestAsync(int count, CancellationToken ct) =>
        guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied
            ? Result.Failure<IReadOnlyList<OrderItem>>(denied.Error!)
            : Result.Success<IReadOnlyList<OrderItem>>(
                await ItemsOf(Newest(db.Set<Order>().AsNoTracking()).Take(count)).ToListAsync(ct));

    /// <returns>
    /// Orders that are being prepared, are paid in full and leave with a carrier, the oldest first, at most <see cref="MaxToShip"/>.
    /// </returns>
    public async Task<Result<IReadOnlyList<OrderItem>>> ListToShipAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<OrderItem>>(denied.Error!);
        }

        return Result.Success<IReadOnlyList<OrderItem>>(await ItemsOf(
                db.Set<Order>().AsNoTracking()
                    .Where(o => o.Status == OrderStatus.Preparing && o.Source != OrderSource.InStore && o.RestRial == 0)
                    .OrderBy(o => o.PaidAt).ThenBy(o => o.Id)
                    .Take(MaxToShip))
            .ToListAsync(ct));
    }

    /// <summary>Begins to prepare several orders. One that is somewhere else by now stays as it is.</summary>
    /// <param name="ids">Of the orders.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>How many it was done for.</returns>
    public async Task<Result<int>> PrepareAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var done = 0;
        foreach (var id in ids)
        {
            var result = await AdvanceAsync(id, OrderStatus.Preparing, null, ct);
            if (result.IsSuccess)
            {
                done++;
            }
            else if (result.Error != ShopErrors.OrderConflict && result.Error != ShopErrors.OrderNotFound)
            {
                return Result.Failure<int>(result.Error!);
            }
        }

        return Result.Success(done);
    }

    private static IQueryable<Order> Newest(IQueryable<Order> orders) =>
        orders.OrderByDescending(o => o.CreatedAt).ThenBy(o => o.Id);

    private IQueryable<OrderItem> ItemsOf(IQueryable<Order> orders) => orders.Select(o => new OrderItem(
        o.Id,
        o.ReferenceCode,
        o.Status,
        RefundsDue.Contains(o.Id),
        UnclearPayments.Contains(o.Id),
        o.Source,
        o.FullName,
        o.City,
        o.ShippingMethodName,
        o.Lines.Count,
        o.TotalRial / ShopProductValidator.RialPerToman,
        o.CreatedAt,
        RestDue.Contains(o.Id) ? o.RestRial / ShopProductValidator.RialPerToman : 0));

    /// <summary>The orders a filter lets through. Performs no authorization.</summary>
    internal async Task<IQueryable<Order>> FilterAsync(OrderFilter filter, CancellationToken ct)
    {
        var orders = db.Set<Order>().AsNoTracking();
        if (filter.Status is { } status)
        {
            orders = orders.Where(o => o.Status == status);
        }

        var failed = filter.Queue == OrderQueue.MessageFailed ? await messages.ListOrdersWithFailedAsync(clock.GetUtcNow(), ct) : [];
        orders = filter.Queue switch
        {
            OrderQueue.NeedsAction => orders.Where(o => NeedingAction.Contains(o.Id)),
            OrderQueue.MessageFailed => orders.Where(o => failed.Contains(o.Id)),
            OrderQueue.RestDue => orders.Where(Order.IsRestDue),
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
            orders = orders.Where(o => EF.Functions.Collate(o.ReferenceCode, Collations.Binary).Contains(code));
        }

        return orders;
    }

    public async Task<Result<OrderCounts>> CountAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<OrderCounts>(denied.Error!);
        }

        var byStatus = await db.Set<Order>().GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, ct);
        return Result.Success(new OrderCounts(
            await CountNeedingActionAsync(ct),
            Of(OrderStatus.Paid),
            Of(OrderStatus.Preparing),
            Of(OrderStatus.Shipped),
            await RefundsDue.Distinct().CountAsync(ct),
            await UnclearPayments.Distinct().CountAsync(ct),
            (await messages.ListOrdersWithFailedAsync(clock.GetUtcNow(), ct)).Count,
            await RestDue.CountAsync(ct),
            byStatus.Values.Sum()));

        int Of(OrderStatus status) => byStatus.GetValueOrDefault(status);
    }

    /// <returns>Only <see cref="OrderCounts.NeedsAction"/>, for the menu on every page.</returns>
    public async Task<Result<int>> CountOpenAsync(CancellationToken ct) =>
        guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied
            ? Result.Failure<int>(denied.Error!)
            : Result.Success(await CountNeedingActionAsync(ct));

    private bool WantsDeliveryReport(OrderPayment payment) =>
        gateways.Named(payment.Gateway)?.WantsDeliveryReport(payment.GatewayReturn) == true;

    private Task<int> CountNeedingActionAsync(CancellationToken ct) => NeedingAction.Distinct().CountAsync(ct);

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

        var arrived = await db.Set<OrderPayment>().AsNoTracking()
            .Where(p => p.OrderId == id && p.Status == OrderPaymentStatus.Succeeded)
            .OrderBy(p => p.VerifiedAt).ThenBy(p => p.Id)
            .ToListAsync(ct);
        var payments = arrived.ConvertAll(p => new OrderFilePayment(
                p.Id,
                p.Gateway,
                p.BankReference,
                p.AmountRial / ShopProductValidator.RialPerToman,
                p.VerifiedAt,
                p.RequiresRefund,
                p.RefundedAt,
                p.RefundReference,
                p.RefundNote,
                (p.RefundAmountRial ?? p.AmountRial) / ShopProductValidator.RialPerToman,
                p.DeliveryReportedAt,
                p.DeliveryReportedAt is null && !p.RequiresRefund && WantsDeliveryReport(p)));
        var attempts = await db.Set<OrderPayment>().AsNoTracking()
            .Where(p => p.OrderId == id && p.Status != OrderPaymentStatus.Succeeded)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
            .Select(p => new OrderFileAttempt(
                p.Id,
                p.Gateway,
                p.GatewayReference,
                p.AmountRial / ShopProductValidator.RialPerToman,
                p.CreatedAt,
                p.Status == OrderPaymentStatus.Pending,
                p.Status == OrderPaymentStatus.Failed && p.GivenUpAt != null && p.ReviewedAt == null,
                p.ReviewedAt,
                p.ReviewNote))
            .ToListAsync(ct);
        var returns = await ListReturnsAsync(id, ct);
        return Result.Success(new OrderFile(
            order.Id,
            order.Mobile,
            order.PaidAt,
            reader.Describe(order),
            payments,
            order.NextStatus,
            order.CanBeCancelled,
            order.CanChangeRecipient,
            order.CanBeReturned,
            order.CanBePaidByHand,
            order.Source,
            order.CancelReason,
            order.CreatedBy is { } maker ? (await staff.FindAsync([maker], ct)).GetValueOrDefault(maker) : null,
            attempts,
            returns,
            await messages.ListAsync(id, ct),
            await ListHistoryAsync(id, ct),
            order.Mobile.Length == 0
                ? 0
                : await db.Set<Order>().CountAsync(
                    o => o.Mobile == order.Mobile
                        && o.Id != id
                        && o.CreatedAt < order.CreatedAt
                        && o.PaidAt != null
                        && o.Status != OrderStatus.Cancelled,
                    ct),
            order.AccessToken,
            payments.Where(p => !p.RequiresRefund).Sum(p => p.AmountToman) - returns.Sum(r => r.RefundToman)));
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
    /// <param name="owesRest">Said on purpose: it leaves the shop although the buyer still owes the rest (ADR-0026).</param>
    public async Task<Result> AdvanceAsync(
        Guid id, OrderStatus to, string? trackingCode, CancellationToken ct, bool hasNoTrackingCode = false, bool owesRest = false)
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

        if (to is not (OrderStatus.Preparing or OrderStatus.Shipped or OrderStatus.Delivered))
        {
            return Result.Failure(ShopErrors.OrderConflict);
        }

        var isUnpaid = false;
        var changed = await ChangeAsync(
            id,
            order =>
            {
                isUnpaid = to == OrderStatus.Shipped && order.OwesRest && !owesRest;
                return !isUnpaid && order.TryAdvance(to, tracking);
            },
            order => new AuditEntry(
                "Order.StatusChanged",
                nameof(Order),
                id,
                new Dictionary<string, string> { ["code"] = order.ReferenceCode, ["status"] = to.ToString() }),
            new OrderEvent(id, OrderEvent.KindOf(to), tracking),
            sendsTrackingCode: tracking is not null,
            ct);
        return isUnpaid ? Result.Failure(ShopErrors.RestUnpaid) : changed;
    }

    /// <summary>Asks the buyer by SMS to pay what is left after the deposit, at most once an hour.</summary>
    public async Task<Result> AskForRestAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Two presses at once would each see no message yet.
        await OrderPlacement.LockAsync(db, id, ct);
        if (await db.Set<Order>().AsNoTracking().SingleOrDefaultAsync(o => o.Id == id, ct) is not { OwesRest: true } order)
        {
            return Result.Failure(ShopErrors.RestChanged);
        }

        var since = clock.GetUtcNow() - RestAskedEvery;
        if (await db.Set<OrderEvent>().AnyAsync(e => e.OrderId == id && e.Kind == OrderEventKind.RestAsked && e.CreatedAt > since, ct))
        {
            return Result.Failure(ShopErrors.RestAskedJustNow);
        }

        if (!await messages.TryAddRestAsync(order, ct))
        {
            return Result.Failure(ShopErrors.OrderConflict);
        }

        db.Add(new OrderEvent(id, OrderEventKind.RestAsked));
        audit.Record(new AuditEntry(
            "Order.RestAsked", nameof(Order), id, new Dictionary<string, string> { ["code"] = order.ReferenceCode }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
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
            new OrderEvent(id, OrderEventKind.TrackingCodeCorrected, tracking),
            sendsTrackingCode: notifyBuyer,
            ct);
    }

    /// <summary>
    /// Cancels an order that was not shipped and returns its stock. Money that arrived has to be refunded afterwards.
    /// </summary>
    /// <param name="id">Of the order.</param>
    /// <param name="reason">Counted in the reports.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <param name="refundToman">
    /// Of an order with something sewn to measure: how much of the money goes back, as typed; null for all of it. The shop
    /// keeps the rest for its work (ADR-0026).
    /// </param>
    public async Task<Result> CancelAsync(Guid id, OrderCancelReason? reason, CancellationToken ct, string? refundToman = null)
    {
        if (guard.Require(Permission.CancelOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        if (reason is not { } why || !Enum.IsDefined(why))
        {
            return Result.Failure(ShopErrors.CancelReasonRequired.For(nameof(OrderFile.CancelReason)));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // A payment or a return that comes now waits, so the money that is counted here is all there is.
        await OrderPlacement.LockAsync(db, id, ct);
        var payments = await db.Set<OrderPayment>().AsNoTracking()
            .Where(p => p.OrderId == id && p.Status == OrderPaymentStatus.Succeeded && !p.RequiresRefund)
            .OrderByDescending(p => p.VerifiedAt).ThenByDescending(p => p.Id)
            .Select(p => new { p.Id, p.AmountRial })
            .ToListAsync(ct);
        var due = payments.Sum(p => p.AmountRial)
            - await db.Set<OrderReturn>().Where(r => r.OrderId == id).SumAsync(r => r.AmountRial - r.OffRestRial, ct);
        var kept = 0m;
        if (refundToman is not null)
        {
            if (!PersianNumber.TryParse(refundToman, out var typed)
                || typed < 0
                || !decimal.IsInteger(typed)
                || typed * ShopProductValidator.RialPerToman > due
                || (typed * ShopProductValidator.RialPerToman < due
                    && !await db.Set<OrderLine>().AnyAsync(l => l.OrderId == id && l.SizeName == SizeNames.MadeToMeasure, ct)))
            {
                return Result.Failure(ShopErrors.RefundAmountInvalid.For(nameof(OrderFile.RefundableToman)));
            }

            kept = due - (typed * ShopProductValidator.RialPerToman);
        }

        var wasPaid = false;
        var changed = await ChangeAsync(
            id,
            order =>
            {
                wasPaid = order.PaidAt is not null;
                return order.TryCancel(why, kept);
            },
            order => new AuditEntry(
                "Order.Cancelled",
                nameof(Order),
                id,
                new Dictionary<string, string>
                {
                    ["code"] = order.ReferenceCode,
                    ["wasPaid"] = wasPaid.ToString(CultureInfo.InvariantCulture),
                    ["keptRial"] = kept.ToString("0", CultureInfo.InvariantCulture),
                }),
            new OrderEvent(id, OrderEventKind.Cancelled),
            sendsTrackingCode: false,
            ct);
        if (!changed.IsSuccess)
        {
            return changed;
        }

        // The order is ours from here on: a payment that arrives now finds it cancelled.
        // What came back before was dealt with then.
        var lines = await db.Set<OrderLine>()
            .Where(l => l.OrderId == id)
            .Select(l => new
            {
                l.VariantId,
                Quantity = l.Quantity - (db.Set<OrderReturnLine>().Where(b => b.OrderLineId == l.Id).Sum(b => (decimal?)b.Quantity) ?? 0),
            })
            .ToListAsync(ct);
        await StockReservation.ReturnAsync(db, cache, lines.Where(l => l.Quantity > 0).Select(l => (l.VariantId, l.Quantity)), ct);

        // The last money goes back first.
        var back = due - kept;
        foreach (var payment in payments)
        {
            var part = Math.Min(back, payment.AmountRial);
            if (part <= 0)
            {
                break;
            }

            back -= part;
            decimal? amount = part == payment.AmountRial ? null : part;
            await db.Set<OrderPayment>().Where(p => p.Id == payment.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.RequiresRefund, true).SetProperty(p => p.RefundAmountRial, amount), ct);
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
        db.Add(new OrderEvent(orderId, OrderEventKind.Refunded, number));
        audit.Record(new AuditEntry(
            "OrderPayment.Refunded", nameof(OrderPayment), paymentId, await OrderCode.ForAuditAsync(db, orderId, ct)));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>Corrects who gets the parcel and where. What the buyer has not been told yet goes to the new number.</summary>
    /// <param name="id">Of the order.</param>
    /// <param name="input">The whole recipient.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Every problem, each with its <see cref="ErrorField"/>.</returns>
    public async Task<Result> ChangeRecipientAsync(Guid id, RecipientInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var (recipient, errors) = CheckoutValidator.Validate(input);
        if (errors.Count > 0)
        {
            return Result.Failure(CheckoutValidator.Join(errors));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var before = string.Empty;
        var changed = await ChangeAsync(
            id,
            order =>
            {
                before = order.Mobile;
                return order.TryChangeRecipient(recipient);
            },
            order => new AuditEntry(
                "Order.RecipientChanged",
                nameof(Order),
                id,
                new Dictionary<string, string>
                {
                    ["code"] = order.ReferenceCode,
                    ["mobileChanged"] = (before != recipient.Mobile).ToString(CultureInfo.InvariantCulture),
                }),
            new OrderEvent(id, OrderEventKind.RecipientChanged),
            sendsTrackingCode: false,
            ct);
        if (!changed.IsSuccess)
        {
            return changed;
        }

        if (before != recipient.Mobile)
        {
            await messages.RedirectAsync(id, recipient.Mobile, ct);
        }

        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>Writes something down about an order, for the staff only.</summary>
    public async Task<Result> AddNoteAsync(Guid id, string? note, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var text = PersianText.Normalize(note);
        if (!CatalogFields.IsVisible(text) || text.Length > TextMaxLength)
        {
            return Result.Failure((text.Length > TextMaxLength ? ShopErrors.TextTooLong : ShopErrors.NoteRequired).For(nameof(OrderFileEvent.Note)));
        }

        db.ChangeTracker.Clear();
        if (!await db.Set<Order>().AnyAsync(o => o.Id == id, ct))
        {
            return Result.Failure(ShopErrors.OrderNotFound);
        }

        db.Add(new OrderEvent(id, OrderEventKind.Note, text));
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>Sends a message about an order again that did not arrive.</summary>
    public async Task<Result> RetryMessageAsync(Guid id, Guid messageId, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        if (!await db.Set<Order>().AnyAsync(o => o.Id == id, ct))
        {
            return Result.Failure(ShopErrors.OrderNotFound);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await messages.TryRetryAsync(messageId, id, ct))
        {
            return Result.Failure(ShopErrors.MessageNotRetried);
        }

        db.Add(new OrderEvent(id, OrderEventKind.MessageRetried));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private async Task<IReadOnlyList<OrderFileReturn>> ListReturnsAsync(Guid id, CancellationToken ct) =>
        await db.Set<OrderReturn>().AsNoTracking()
            .Where(r => r.OrderId == id)
            .OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .Select(r => new OrderFileReturn(
                r.Id,
                r.Reason,
                r.Note,
                r.AmountRial / ShopProductValidator.RialPerToman,
                (r.AmountRial - r.OffRestRial) / ShopProductValidator.RialPerToman,
                r.CreatedAt,
                r.RefundedAt,
                r.RefundReference,
                r.Lines.Join(db.Set<OrderLine>(), l => l.OrderLineId, l => l.Id, (back, line) => new { back, line })
                    .OrderBy(x => x.line.LineNumber)
                    .Select(x => new OrderFileReturnLine(
                        x.line.ProductName,
                        x.line.ColorName,
                        x.line.SizeName,
                        x.line.SaleUnit,
                        x.back.Quantity,
                        x.back.AmountRial / ShopProductValidator.RialPerToman,
                        x.back.IsRestocked))
                    .ToList()))
            .ToListAsync(ct);

    private async Task<IReadOnlyList<OrderFileEvent>> ListHistoryAsync(Guid id, CancellationToken ct)
    {
        var events = await db.Set<OrderEvent>().AsNoTracking()
            .Where(e => e.OrderId == id)
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Kind)
            .ToListAsync(ct);
        var names = await staff.FindAsync([.. events.Select(e => e.CreatedBy).OfType<Guid>().Distinct()], ct);
        return [.. events.Select(e => new OrderFileEvent(
            e.Kind, e.CreatedAt, e.CreatedBy is { } actor ? names.GetValueOrDefault(actor) : null, e.Note))];
    }

    private static bool IsTrackingCode(string text) => CatalogFields.IsVisible(text) && text.Length <= TrackingCodeMaxLength;

    private async Task<Result> ChangeAsync(
        Guid id,
        Func<Order, bool> change,
        Func<Order, AuditEntry> describe,
        OrderEvent history,
        bool sendsTrackingCode,
        CancellationToken ct)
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
        db.Add(history);
        if (history.Kind == OrderEventKind.Delivered)
        {
            // The worker tells it, and again until it is accepted.
            var paid = await db.Set<OrderPayment>()
                .Where(p => p.OrderId == id && p.Status == OrderPaymentStatus.Succeeded && !p.RequiresRefund).ToListAsync(ct);
            paid.FindAll(WantsDeliveryReport).ForEach(p => p.ReportDelivery(clock.GetUtcNow()));
        }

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
