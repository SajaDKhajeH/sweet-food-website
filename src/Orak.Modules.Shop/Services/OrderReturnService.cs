using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Goods and money that go back after an order was paid (SHOP.md §4). The money itself goes back outside this system. For
/// the owner only.
/// </summary>
public sealed class OrderReturnService(
    OrakDbContext db, IPermissionGuard guard, IAuditService audit, ICacheInvalidationPublisher cache, TimeProvider clock)
{
    /// <summary>Key in the details of a validation error: the property that caused it, or <see cref="LineField"/>.</summary>
    public const string ErrorField = ShopErrors.Field;

    /// <summary>A technical limit; what the buyer paid is the real one.</summary>
    private const decimal MaxToman = 1_000_000_000_000;

    /// <summary>How an error names a property of the line at an index of the form.</summary>
    public static string LineField(int index, string property) => $"{nameof(OrderReturnInput.Lines)}-{index}-{property}";

    public async Task<Result<OrderReturnForm>> StartAsync(Guid orderId, CancellationToken ct)
    {
        if (guard.Require(Permission.CancelOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<OrderReturnForm>(denied.Error!);
        }

        db.ChangeTracker.Clear();
        if (await FindLeftAsync(orderId, ct) is not { } left)
        {
            return Result.Failure<OrderReturnForm>(ShopErrors.OrderConflict);
        }

        const int rial = ShopProductValidator.RialPerToman;
        return Result.Success(new OrderReturnForm(
            new OrderReturnInput
            {
                Lines =
                [
                    .. left.Lines.Where(l => l.Quantity > 0).Select(l => new OrderReturnLineInput
                    {
                        LineId = l.Line.Id,
                        ProductName = l.Line.ProductName,
                        ColorName = l.Line.ColorName,
                        SizeName = l.Line.SizeName,
                        SaleUnit = l.Line.SaleUnit,
                        UnitPriceToman = l.Line.NetRial / l.Line.Quantity / rial,
                        QuantityLeft = l.Quantity,
                        AmountLeftToman = l.AmountRial / rial,
                    }),
                ],
            },
            left.AmountRial / rial,
            left.RestRial / rial,
            left.Gateways));
    }

    /// <returns>Every problem of the form, each with its <see cref="ErrorField"/>.</returns>
    public async Task<Result> CreateAsync(Guid orderId, OrderReturnInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.CancelOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Two returns at once would each see all of it left.
        await OrderPlacement.LockAsync(db, orderId, ct);
        if (await FindLeftAsync(orderId, ct) is not { } left)
        {
            return Result.Failure(ShopErrors.OrderConflict);
        }

        var errors = new Dictionary<string, Error>();
        var lines = ReadLines(input, left, errors);
        var other = ReadAmount(input.OtherToman, nameof(input.OtherToman), errors);
        var note = PersianText.Normalize(input.Note);
        if (note.Length > OrderService.TextMaxLength)
        {
            errors[nameof(input.Note)] = ShopErrors.TextTooLong;
        }

        var reference = PersianText.Normalize(input.RefundReference);
        if (reference.Length > 0 && (!CatalogFields.IsVisible(reference) || reference.Length > OrderService.TrackingCodeMaxLength))
        {
            errors[nameof(input.RefundReference)] = ShopErrors.RefundReferenceInvalid;
        }

        if (input.Reason is not { } reason || !Enum.IsDefined(reason))
        {
            reason = OrderReturnReason.Other;
            errors[nameof(input.Reason)] = ShopErrors.ReturnReasonRequired;
        }

        var back = new OrderReturn(orderId, reason, note.Length == 0 ? null : note, other, lines.Select(l => l.Back));
        if (errors.Count == 0 && lines.Count == 0 && back.AmountRial == 0)
        {
            return Result.Failure(ShopErrors.ReturnEmpty);
        }

        if (errors.Count == 0 && back.AmountRial > left.AmountRial)
        {
            return Result.Failure(ShopErrors.ReturnTooMuch);
        }

        if (errors.Count > 0)
        {
            return Result.Failure(CheckoutValidator.Join(errors));
        }

        // What is owed gets less before money goes back.
        back.SettleWith(left.RestRial);
        if (back.OffRestRial > 0)
        {
            await db.Set<Order>().Where(o => o.Id == orderId)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.RestRial, o => o.RestRial - back.OffRestRial), ct);
        }

        if (back.RefundRial > 0 && reference.Length > 0)
        {
            back.MarkRefunded(clock.GetUtcNow(), reference);
        }

        db.Add(back);
        db.Add(new OrderEvent(orderId, OrderEventKind.Returned, back.Note));
        audit.Record(new AuditEntry(
            "Order.Returned",
            nameof(Order),
            orderId,
            new Dictionary<string, string>(await OrderCode.ForAuditAsync(db, orderId, ct))
            {
                ["amountRial"] = back.AmountRial.ToString("0", CultureInfo.InvariantCulture),
            }));
        var restocked = lines.Where(l => l.Back.IsRestocked).Select(l => (l.VariantId, l.Back.Quantity)).ToList();
        if (restocked.Count > 0)
        {
            await StockReservation.ReturnAsync(db, cache, restocked, ct);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>Notes that the money of a return was given back.</summary>
    public async Task<Result> RecordRefundAsync(Guid returnId, string? reference, CancellationToken ct)
    {
        if (guard.Require(Permission.CancelOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var number = PersianText.Normalize(reference);
        if (!CatalogFields.IsVisible(number) || number.Length > OrderService.TrackingCodeMaxLength)
        {
            return Result.Failure(ShopErrors.RefundReferenceInvalid.For(nameof(OrderReturnInput.RefundReference)));
        }

        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var recorded = await db.Set<OrderReturn>()
            .Where(r => r.Id == returnId && r.AmountRial > r.OffRestRial && r.RefundedAt == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.RefundedAt, clock.GetUtcNow()).SetProperty(r => r.RefundReference, number), ct);
        if (recorded == 0)
        {
            return Result.Failure(ShopErrors.OrderConflict);
        }

        var orderId = await db.Set<OrderReturn>().Where(r => r.Id == returnId).Select(r => r.OrderId).SingleAsync(ct);
        db.Add(new OrderEvent(orderId, OrderEventKind.Refunded, number));
        audit.Record(new AuditEntry(
            "OrderReturn.Refunded", nameof(OrderReturn), returnId, await OrderCode.ForAuditAsync(db, orderId, ct)));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private static List<(Guid VariantId, OrderReturnLine Back)> ReadLines(
        OrderReturnInput input, Left left, Dictionary<string, Error> errors)
    {
        var lines = new List<(Guid VariantId, OrderReturnLine Back)>();
        for (var i = 0; i < input.Lines.Count; i++)
        {
            var typed = input.Lines[i];
            var sold = left.Lines.SingleOrDefault(l => l.Line.Id == typed.LineId);
            var amount = ReadAmount(typed.AmountToman, LineField(i, nameof(typed.AmountToman)), errors);
            var quantity = 0m;
            if (!string.IsNullOrWhiteSpace(typed.Quantity)
                && (!SaleQuantity.TryParse(typed.Quantity, out quantity)
                    || sold is null
                    || quantity > sold.Quantity

                    // Each would be held against all that is left.
                    || lines.Exists(l => l.Back.OrderLineId == sold.Line.Id)
                    || (sold.Line.SaleUnit == SaleUnit.Piece && !decimal.IsInteger(quantity))))
            {
                errors[LineField(i, nameof(typed.Quantity))] = ShopErrors.ReturnQuantityInvalid;
                continue;
            }

            if (sold is null || (quantity == 0 && amount == 0))
            {
                continue;
            }

            if (quantity == 0)
            {
                // Money without goods belongs into the other amount.
                errors[LineField(i, nameof(typed.Quantity))] = ShopErrors.ReturnQuantityInvalid;
            }
            else if (amount > sold.AmountRial)
            {
                errors[LineField(i, nameof(typed.AmountToman))] = ShopErrors.ReturnAmountInvalid;
            }
            else
            {
                // What was sewn for one person cannot be sold to another, and its stock counts orders, not goods.
                var isRestocked = typed.Restock && sold.Line.SizeName != SizeNames.MadeToMeasure;
                lines.Add((sold.Line.VariantId, new OrderReturnLine(sold.Line.Id, quantity, amount, isRestocked)));
            }
        }

        return lines;
    }

    /// <returns>In Rial; zero when nothing was typed.</returns>
    private static decimal ReadAmount(string? text, string field, Dictionary<string, Error> errors)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        if (PersianNumber.TryParse(text, out var toman)
            && toman is >= 0 and <= MaxToman && decimal.IsInteger(toman))
        {
            return toman * ShopProductValidator.RialPerToman;
        }

        errors[field] = ShopErrors.ReturnAmountInvalid;
        return 0;
    }

    /// <returns>Null when nothing of the order can go back.</returns>
    private async Task<Left?> FindLeftAsync(Guid orderId, CancellationToken ct)
    {
        if (await db.Set<Order>().AsNoTracking().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == orderId, ct)
            is not { CanBeReturned: true } order)
        {
            return null;
        }

        var paid = await db.Set<OrderPayment>()
            .Where(p => p.OrderId == orderId && p.Status == OrderPaymentStatus.Succeeded && !p.RequiresRefund)
            .Select(p => new { p.AmountRial, p.Gateway })
            .ToListAsync(ct);
        var returns = await db.Set<OrderReturn>().AsNoTracking().Include(r => r.Lines).Where(r => r.OrderId == orderId).ToListAsync(ct);
        var back = returns.SelectMany(r => r.Lines).ToLookup(l => l.OrderLineId);
        return new Left(
            paid.Sum(p => p.AmountRial) - returns.Sum(r => r.RefundRial) + order.RestRial,
            order.RestRial,
            [
                .. order.Lines.OrderBy(l => l.LineNumber).Select(l => new LineLeft(
                    l, l.Quantity - back[l.Id].Sum(b => b.Quantity), l.NetRial - back[l.Id].Sum(b => b.AmountRial))),
            ],
            [.. paid.Select(p => p.Gateway).Distinct()]);
    }

    private sealed record Left(decimal AmountRial, decimal RestRial, IReadOnlyList<LineLeft> Lines, IReadOnlyList<string> Gateways);

    private sealed record LineLeft(OrderLine Line, decimal Quantity, decimal AmountRial);
}
