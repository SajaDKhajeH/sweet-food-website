using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>Where the gateway sends the buyer. Nothing in the address counts, except which payment it is about.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentReturnModel(PaymentService payments, IPaymentGateway gateway) : PageModel
{
    public async Task<IActionResult> OnGetAsync(CancellationToken ct) =>
        await payments.CompleteAsync(Request.Query[gateway.ReferenceParameter], ct) switch
        {
            null => NotFound(),
            { Outcome: PaymentOutcome.Succeeded } paid => Redirect(ShopAddress.Order(paid.AccessToken)),
            { Outcome: PaymentOutcome.NotPaid } open => Redirect(ShopAddress.Order(open.AccessToken, PaymentNotice.NotPaid)),
            var unclear => Redirect(ShopAddress.Order(unclear.AccessToken, PaymentNotice.Waiting)),
        };
}
