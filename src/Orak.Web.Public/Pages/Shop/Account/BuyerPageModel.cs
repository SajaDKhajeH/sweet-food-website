using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop.Account;

/// <summary>A page for buyers who are signed in; everybody else is sent to the sign-in first.</summary>
public abstract class BuyerPageModel(CurrentBuyer currentBuyer) : PageModel
{
    public SignedInBuyer Buyer { get; private set; } = null!;

    public override async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        if (await currentBuyer.GetAsync(HttpContext.RequestAborted) is not { } buyer)
        {
            context.Result = Redirect(AccountAddress.Login);
            return;
        }

        Buyer = buyer;
        await next();
    }
}
