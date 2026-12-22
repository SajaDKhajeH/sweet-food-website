using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Payments;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>Stands for the page of the bank; exists only with the fake gateway, which Production refuses.</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FakeGatewayModel(IPaymentGateway gateway) : PageModel
{
    public FakePaymentGateway.Payment Payment { get; private set; } = null!;

    [BindProperty(SupportsGet = true)]
    public string Reference { get; set; } = string.Empty;

    public IActionResult OnGet() => Find() is null ? NotFound() : Page();

    public IActionResult OnPost(PaymentOutcome outcome)
    {
        if (Find() is not { } fake)
        {
            return NotFound();
        }

        fake.Decide(Reference, outcome);
        return Redirect(Payment.ReturnUrl.AbsoluteUri);
    }

    private FakePaymentGateway? Find()
    {
        if (gateway is not FakePaymentGateway fake || fake.Find(Reference ?? string.Empty) is not { } payment)
        {
            return null;
        }

        Payment = payment;
        return fake;
    }
}
