using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Public.Pages.Shop.Account;

/// <summary>Asks for the code. It has an address of its own, because phones load a page again after a look at the SMS.</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Account)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CodeModel(BuyerLoginService logins, CurrentBuyer currentBuyer) : PageModel
{
    [BindProperty(SupportsGet = true, Name = AccountAddress.CheckoutName)]
    public bool ToCheckout { get; set; }

    /// <summary>The slug of a product, which anybody can write.</summary>
    [BindProperty(SupportsGet = true, Name = AccountAddress.ReviewName)]
    public string? ToReview { get; set; }

    public BuyerLoginState Login { get; private set; } = null!;

    /// <summary>Another code is on its way.</summary>
    public bool IsSentAgain { get; private set; }

    public Error? Problem { get; private set; }

    private string? LoginId => BuyerCookies.Read(Request, BuyerCookies.Login);

    public async Task<IActionResult> OnGetAsync(bool sent, CancellationToken ct)
    {
        if (await currentBuyer.GetAsync(ct) is not null)
        {
            return Redirect(AccountAddress.After(ToCheckout, ToReview));
        }

        IsSentAgain = sent;
        return Show(null);
    }

    public async Task<IActionResult> OnPostAsync(string? code, CancellationToken ct)
    {
        var entered = await logins.EnterCodeAsync(LoginId, code, ct);
        if (!entered.IsSuccess)
        {
            return Show(entered.Error);
        }

        // The cookie of the sign-in goes with the browser; the same form, sent twice, needs it once more.
        BuyerCookies.Write(Response, BuyerCookies.Session, entered.Value, BuyerSessions.Lifetime);
        FavoriteCookies.AskAgain(Response);
        return Redirect(AccountAddress.After(ToCheckout, ToReview));
    }

    public async Task<IActionResult> OnPostResendAsync(CancellationToken ct)
    {
        var sent = await logins.ResendAsync(LoginId, ct);
        return sent.IsSuccess
            ? Redirect(AccountAddress.CodeFor(ToCheckout, ToReview, "sent=true"))
            : Show(sent.Error);
    }

    private IActionResult Show(Error? problem)
    {
        if (logins.Describe(LoginId) is not { } login)
        {
            return Redirect(AccountAddress.LoginFor(ToCheckout, ToReview, "over=true"));
        }

        Login = login;
        Problem = problem;
        return Page();
    }
}
