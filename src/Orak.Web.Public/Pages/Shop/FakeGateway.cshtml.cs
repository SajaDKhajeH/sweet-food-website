using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Payments;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>Stands for the page of the bank; exists only with the fake gateway, which Production refuses.</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FakeGatewayModel(PaymentGateways gateways) : PageModel
{
    public FakePaymentGateway.Payment Payment { get; private set; } = null!;

    public OnlinePaymentMethod Method { get; private set; }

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
        foreach (var fake in gateways.All.OfType<FakePaymentGateway>())
        {
            if (fake.Find(Reference ?? string.Empty) is { } payment)
            {
                (Payment, Method) = (payment, fake.Method);
                return fake;
            }
        }

        return null;
    }
}
