using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Payments;
using Orak.Web.Common;

namespace Orak.Web.Public;

internal static class PaymentMethodNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, OnlinePaymentMethod method) => method switch
    {
        OnlinePaymentMethod.Card => localizer["Public.PayWith.Card"],
        OnlinePaymentMethod.SnappPay => localizer["Public.PayWith.SnappPay"],
        OnlinePaymentMethod.Digipay => localizer["Public.PayWith.Digipay"],
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "It has no name."),
    };

    public static string HelpFor(IStringLocalizer<SharedResource> localizer, OnlinePaymentMethod method) => method switch
    {
        OnlinePaymentMethod.Card => localizer["Public.PayWith.CardHelp"],
        OnlinePaymentMethod.SnappPay => localizer["Public.PayWith.SnappPayHelp"],
        OnlinePaymentMethod.Digipay => localizer["Public.PayWith.DigipayHelp"],
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "It has no name."),
    };
}
