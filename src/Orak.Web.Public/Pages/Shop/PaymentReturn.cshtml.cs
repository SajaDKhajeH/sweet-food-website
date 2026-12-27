using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>
/// Where the gateway sends the buyer, some of them with a form. Nothing of it is believed; it says which payment it is about
/// and what the gateway has to be asked with. So the form of another site is welcome here, and only here.
/// </summary>
[IgnoreAntiforgeryToken]
[EnableRateLimiting(PublicRateLimit.PaymentReturn)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentReturnModel(PaymentService payments, PaymentGateways gateways, PageCache pageCache) : PageModel
{
    public Task<IActionResult> OnGetAsync(string? reference, CancellationToken ct) => CompleteAsync(reference, null, ct);

    public async Task<IActionResult> OnPostAsync(string? reference, CancellationToken ct)
    {
        try
        {
            return await CompleteAsync(reference, Request.HasFormContentType ? await Request.ReadFormAsync(ct) : null, ct);
        }
        catch (InvalidDataException)
        {
            return BadRequest();
        }
    }

    private async Task<IActionResult> CompleteAsync(string? path, IFormCollection? form, CancellationToken ct)
    {
        string? Query(string name) => Request.Query[name].FirstOrDefault();
        string? Field(string name) => form?[name].FirstOrDefault() ?? Query(name);

        switch (await payments.CompleteAsync(path ?? gateways.ReadReference(Query), Field, ct))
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
