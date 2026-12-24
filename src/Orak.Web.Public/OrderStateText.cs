using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Time;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>The sentence below the status of an order: what has happened and what the buyer can do.</summary>
internal static class OrderStateText
{
    public static string For(IStringLocalizer<SharedResource> localizer, IDateFormatter dates, BuyerOrderState state) => state switch
    {
        { Status: OrderStatus.PendingPayment, CanBePaid: true } =>
            localizer["Public.OrderState.PayUntil", dates.FormatDateTime(state.ReservedUntil)],
        { Status: OrderStatus.PendingPayment } => localizer["Public.OrderState.PaymentOver"],
        { Status: OrderStatus.Paid } => localizer["Public.OrderState.Paid"],
        { Status: OrderStatus.Preparing, Sewing: { } sewing } => SewingTexts.Sentence(localizer, sewing.Stage),
        { Status: OrderStatus.Preparing } => localizer["Public.OrderState.Preparing"],
        { Status: OrderStatus.Shipped, Since: { } at } => localizer["Public.OrderState.ShippedAt", dates.FormatDate(at)],
        { Status: OrderStatus.Shipped } => localizer["Public.OrderState.Shipped"],
        { Status: OrderStatus.Delivered, IsSent: false } => localizer["Public.OrderState.InStore"],
        { Status: OrderStatus.Delivered, Since: { } at } => localizer["Public.OrderState.DeliveredAt", dates.FormatDate(at)],
        { Status: OrderStatus.Delivered } => localizer["Public.OrderState.Delivered"],
        { Status: OrderStatus.Cancelled, Since: { } at } => localizer["Public.OrderState.CancelledAt", dates.FormatDate(at)],
        { Status: OrderStatus.Cancelled } => localizer["Public.OrderState.Cancelled"],
        { Status: OrderStatus.Expired } => localizer["Public.OrderState.Expired"],
        _ => throw new ArgumentOutOfRangeException(nameof(state), state.Status, "A status without a sentence."),
    };
}
