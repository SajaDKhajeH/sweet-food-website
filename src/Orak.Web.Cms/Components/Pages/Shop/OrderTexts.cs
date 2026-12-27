using Microsoft.Extensions.Localization;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>What the choices and events of an order are called.</summary>
internal static class OrderTexts
{
    public static string For(IStringLocalizer<SharedResource> localizer, OrderSource source) => source switch
    {
        OrderSource.Site => localizer["Cms.Order.Source.Site"],
        OrderSource.Phone => localizer["Cms.Order.Source.Phone"],
        OrderSource.InStore => localizer["Cms.Order.Source.InStore"],
        _ => throw Unnamed(source),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, OrderCancelReason reason) => reason switch
    {
        OrderCancelReason.OutOfStock => localizer["Cms.Order.CancelReason.OutOfStock"],
        OrderCancelReason.BuyerRequest => localizer["Cms.Order.CancelReason.BuyerRequest"],
        OrderCancelReason.Payment => localizer["Cms.Order.CancelReason.Payment"],
        OrderCancelReason.Other => localizer["Cms.Order.CancelReason.Other"],
        _ => throw Unnamed(reason),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, OrderReturnReason reason) => reason switch
    {
        OrderReturnReason.TooShort => localizer["Cms.Return.Reason.TooShort"],
        OrderReturnReason.Defective => localizer["Cms.Return.Reason.Defective"],
        OrderReturnReason.WrongItem => localizer["Cms.Return.Reason.WrongItem"],
        OrderReturnReason.BuyerChangedMind => localizer["Cms.Return.Reason.BuyerChangedMind"],
        OrderReturnReason.WrongSize => localizer["Cms.Return.Reason.WrongSize"],
        OrderReturnReason.Other => localizer["Cms.Return.Reason.Other"],
        _ => throw Unnamed(reason),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, ManualPaymentMethod method) => method switch
    {
        ManualPaymentMethod.CardToCard => localizer["Cms.Order.PaidBy.CardToCard"],
        ManualPaymentMethod.PosTerminal => localizer["Cms.Order.PaidBy.PosTerminal"],
        ManualPaymentMethod.Cash => localizer["Cms.Order.PaidBy.Cash"],
        _ => throw Unnamed(method),
    };

    /// <param name="localizer">Has the texts.</param>
    /// <param name="gateway">As stored with a payment.</param>
    public static string PaidBy(IStringLocalizer<SharedResource> localizer, string gateway) =>
        Enum.TryParse<ManualPaymentMethod>(gateway, out var method) && Enum.IsDefined(method)
            ? For(localizer, method)
            : For(localizer, PaymentGateways.MethodOf(gateway));

    public static string For(IStringLocalizer<SharedResource> localizer, OnlinePaymentMethod method) => method switch
    {
        OnlinePaymentMethod.Card => localizer["Cms.Order.PaidBy.Gateway"],
        OnlinePaymentMethod.SnappPay => localizer["Cms.Order.PaidBy.SnappPay"],
        OnlinePaymentMethod.Digipay => localizer["Cms.Order.PaidBy.Digipay"],
        _ => throw Unnamed(method),
    };

    /// <summary>
    /// How the money of a payment goes back when it was lent to the buyer: only through the company that lent it, or the
    /// buyer goes on paying instalments.
    /// </summary>
    /// <returns>Null for every other payment.</returns>
    public static string? RefundWay(IStringLocalizer<SharedResource> localizer, string gateway) =>
        PaymentGateways.MethodOf(gateway) is var method and not OnlinePaymentMethod.Card
            ? localizer["Cms.Order.RefundByLender", For(localizer, method)].Value
            : null;

    /// <summary>The same for money that several payments brought: a deposit and its rest may have come in different ways.</summary>
    public static string? RefundWay(IStringLocalizer<SharedResource> localizer, IEnumerable<string> gateways)
    {
        var ways = gateways.Select(gateway => RefundWay(localizer, gateway)).OfType<string>().Distinct().ToList();
        return ways.Count > 0 ? string.Join(' ', ways) : null;
    }

    public static string For(IStringLocalizer<SharedResource> localizer, OrderMessageKind kind) => kind switch
    {
        OrderMessageKind.NewToOwner => localizer["Cms.Order.Message.New"],
        OrderMessageKind.Paid => localizer["Cms.Order.Message.Paid"],
        OrderMessageKind.Shipped => localizer["Cms.Order.Message.Shipped"],
        OrderMessageKind.RestAsked => localizer["Cms.Order.Message.RestAsked"],
        OrderMessageKind.RestPaidToOwner => localizer["Cms.Order.Message.RestPaid"],
        _ => throw Unnamed(kind),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, OutboxStatus status) => status switch
    {
        OutboxStatus.Pending => localizer["Cms.Order.Message.Queued"],
        OutboxStatus.Sent => localizer["Cms.Order.Message.Sent"],
        OutboxStatus.Failed => localizer["Cms.Order.Message.Failed"],
        _ => throw Unnamed(status),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, OrderEventKind kind) => kind switch
    {
        OrderEventKind.Paid => localizer["Cms.Order.Event.Paid"],
        OrderEventKind.Preparing => localizer["Cms.Order.Event.Preparing"],
        OrderEventKind.Shipped => localizer["Cms.Order.Event.Shipped"],
        OrderEventKind.Delivered => localizer["Cms.Order.Event.Delivered"],
        OrderEventKind.Cancelled => localizer["Cms.Order.Event.Cancelled"],
        OrderEventKind.Expired => localizer["Cms.Order.Event.Expired"],
        OrderEventKind.TrackingCodeCorrected => localizer["Cms.Order.Event.TrackingCodeCorrected"],
        OrderEventKind.RecipientChanged => localizer["Cms.Order.Event.RecipientChanged"],
        OrderEventKind.PaymentUnclear => localizer["Cms.Order.Event.PaymentUnclear"],
        OrderEventKind.PaymentReviewed => localizer["Cms.Order.Event.PaymentReviewed"],
        OrderEventKind.Refunded => localizer["Cms.Order.Event.Refunded"],
        OrderEventKind.MessageRetried => localizer["Cms.Order.Event.MessageRetried"],
        OrderEventKind.Returned => localizer["Cms.Order.Event.Returned"],
        OrderEventKind.RestPaid => localizer["Cms.Order.Event.RestPaid"],
        OrderEventKind.RestAsked => localizer["Cms.Order.Event.RestAsked"],
        OrderEventKind.Note => localizer["Cms.Order.Event.Note"],
        _ => throw Unnamed(kind),
    };

    /// <summary>Somebody who bought over the counter may have left no name.</summary>
    public static string Buyer(IStringLocalizer<SharedResource> localizer, string name) =>
        name.Length == 0 ? localizer["Cms.Order.NoName"] : FaDigits.ToPersian(name);

    private static ArgumentOutOfRangeException Unnamed<T>(T value) => new(nameof(value), value, "It has no name.");
}
