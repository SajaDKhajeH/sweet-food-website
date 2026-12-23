using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// For payments the gateway never answered about: the buyer may have paid for an order that expired (SHOP.md §4). Only a
/// new answer of the gateway pays the order; what the owner finds out is a note.
/// </summary>
public sealed class PaymentReviewService(
    OrakDbContext db, PaymentService payments, IPermissionGuard guard, IAuditService audit, TimeProvider clock)
{
    /// <returns>A failure when the gateway still does not know.</returns>
    public async Task<Result<PaymentOutcome>> AskAgainAsync(Guid paymentId, CancellationToken ct)
    {
        if (guard.Require(Permission.CancelOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<PaymentOutcome>(denied.Error!);
        }

        db.ChangeTracker.Clear();
        if (await Unclear(paymentId).AsNoTracking().SingleOrDefaultAsync(ct) is not { } payment)
        {
            return Result.Failure<PaymentOutcome>(ShopErrors.OrderConflict);
        }

        var outcome = await payments.SettleAsync(payment, ct);
        if (outcome == PaymentOutcome.Unknown)
        {
            return Result.Failure<PaymentOutcome>(ShopErrors.PaymentStillUnclear);
        }

        if (outcome != PaymentOutcome.Succeeded)
        {
            await CloseAsync(payment.Id, payment.OrderId, note: null, ct);
        }

        return Result.Success(outcome);
    }

    /// <summary>Notes what the panel of the gateway says about it.</summary>
    /// <param name="paymentId">Of the payment.</param>
    /// <param name="note">What was found and done.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> ReviewAsync(Guid paymentId, string? note, CancellationToken ct)
    {
        if (guard.Require(Permission.CancelOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var text = PersianText.Normalize(note);
        if (!CatalogFields.IsVisible(text) || text.Length > OrderService.TextMaxLength)
        {
            return Result.Failure((text.Length > OrderService.TextMaxLength ? ShopErrors.TextTooLong : ShopErrors.NoteRequired)
                .For(nameof(OrderFileAttempt.ReviewNote)));
        }

        db.ChangeTracker.Clear();
        var orderId = await Unclear(paymentId).Select(p => (Guid?)p.OrderId).SingleOrDefaultAsync(ct);
        return orderId is { } order && await CloseAsync(paymentId, order, text, ct)
            ? Result.Success()
            : Result.Failure(ShopErrors.OrderConflict);
    }

    private async Task<bool> CloseAsync(Guid paymentId, Guid orderId, string? note, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // The order before its payment, as everywhere: the event locks it too, and an answer of the gateway may arrive now.
        await OrderPlacement.LockAsync(db, orderId, ct);
        var closed = await Unclear(paymentId).ExecuteUpdateAsync(
            s => s.SetProperty(p => p.ReviewedAt, clock.GetUtcNow()).SetProperty(p => p.ReviewNote, note), ct);
        if (closed == 0)
        {
            return false;
        }

        db.Add(new OrderEvent(orderId, OrderEventKind.PaymentReviewed, note));
        audit.Record(new AuditEntry(
            "OrderPayment.Reviewed", nameof(OrderPayment), paymentId, await OrderCode.ForAuditAsync(db, orderId, ct)));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private IQueryable<OrderPayment> Unclear(Guid id) => db.Set<OrderPayment>()
        .Where(OrderPayment.IsUnclear).Where(p => p.Id == id);
}
