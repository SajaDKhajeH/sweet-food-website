using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Text;

namespace Orak.Web.Common;

internal static class ShippingPriceNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, decimal priceToman, bool isPaidToCarrier) =>
        isPaidToCarrier ? localizer["Shop.Shipping.PaidToCarrier"]
        : priceToman == 0 ? localizer["Shop.Shipping.Free"]
        : localizer["Shop.Price.Amount", PersianNumber.Format(priceToman)];
}
