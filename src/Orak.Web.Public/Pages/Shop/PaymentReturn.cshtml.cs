using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>Where the gateway sends the buyer. Nothing in the address counts, except which payment it is about.</summary>
[EnableRateLimiting(PublicRateLimit.PaymentReturn)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentReturnModel(PaymentService payments, IPaymentGateway gateway, PageCache pageCache) : PageModel
{
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        switch (await payments.CompleteAsync(Request.Query[gateway.ReferenceParameter], ct))
        {
            case null:
                return NotFound();
            case { Outcome: PaymentOutcome.Succeeded } paid:
                // An order that had expired takes its stock again.
                await pageCache.ForgetCurrentAsync(HttpContext);
                return Redirect(ShopAddress.Order(paid.AccessToken));
            case { Outcome: PaymentOutcome.NotPaid } open:
                return Redirect(ShopAddress.Order(open.AccessToken, PaymentNotice.NotPaid));
            case var unclear:
                return Redirect(ShopAddress.Order(unclear.AccessToken, PaymentNotice.Waiting));
        }
    }
}
