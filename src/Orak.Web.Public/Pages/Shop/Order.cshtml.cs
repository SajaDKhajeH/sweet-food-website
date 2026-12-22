using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>For whoever has the link: buyers have no account.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrderModel(OrderReader orders) : PageModel
{
    public OrderDetails Order { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string accessToken, CancellationToken ct)
    {
        if (await orders.FindAsync(accessToken, ct) is not { } order)
        {
            return NotFound();
        }

        // The address is the key to the order, so only the host is ever told. Not "no-referrer": with that, browsers send
        // the forms of the page with "Origin: null".
        Response.Headers["Referrer-Policy"] = "strict-origin";
        Order = order;
        return Page();
    }
}
