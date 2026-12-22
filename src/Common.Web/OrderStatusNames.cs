using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;

namespace Orak.Web.Common;

internal static class OrderStatusNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, OrderStatus status) => status switch
    {
        OrderStatus.PendingPayment => localizer["Shop.Order.PendingPayment"],
        OrderStatus.Paid => localizer["Shop.Order.Paid"],
        OrderStatus.Preparing => localizer["Shop.Order.Preparing"],
        OrderStatus.Shipped => localizer["Shop.Order.Shipped"],
        OrderStatus.Delivered => localizer["Shop.Order.Delivered"],
        OrderStatus.Cancelled => localizer["Shop.Order.Cancelled"],
        OrderStatus.Expired => localizer["Shop.Order.Expired"],
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "A status without a name."),
    };
}
