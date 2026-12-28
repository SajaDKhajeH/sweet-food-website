using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Public.Pages.Shop.Account;

/// <summary>Asks for the mobile number. The same page for a buyer who comes for the first time.</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Account)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LoginModel(BuyerLoginService logins, LoginCodeDelivery delivery, CurrentBuyer currentBuyer) : PageModel
{
    [BindProperty]
    public string? Mobile { get; set; }

    [BindProperty(SupportsGet = true, Name = AccountAddress.CheckoutName)]
    public bool ToCheckout { get; set; }

    /// <summary>The slug of a product, which anybody can write.</summary>
    [BindProperty(SupportsGet = true, Name = AccountAddress.ReviewName)]
    public string? ToReview { get; set; }

    /// <summary>The code will stand on the next page: this is a test site.</summary>
    public bool IsCodeShown { get; private set; }

    /// <summary>The sign-in took too long and starts again.</summary>
    public bool IsOver { get; private set; }

    public Error? Problem { get; private set; }

    public async Task<IActionResult> OnGetAsync(bool over, CancellationToken ct)
    {
        if (!await delivery.WorksAsync(ct))
        {
            return NotFound();
        }

        if (await currentBuyer.GetAsync(ct) is not null)
        {
            return Redirect(AccountAddress.After(ToCheckout, ToReview));
        }

        IsOver = over;
        IsCodeShown = await delivery.IsShownAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!await delivery.WorksAsync(ct))
        {
            return NotFound();
        }

        var started = await logins.StartAsync(Mobile, ct);
        if (started.IsSuccess)
        {
            BuyerCookies.Write(Response, BuyerCookies.Login, started.Value);
            return Redirect(AccountAddress.CodeFor(ToCheckout, ToReview));
        }

        Problem = started.Error;
        IsCodeShown = await delivery.IsShownAsync(ct);
        return Page();
    }
}
