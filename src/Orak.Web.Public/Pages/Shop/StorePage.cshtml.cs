using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

[OutputCache(PolicyName = PageCachePolicy.Plain)]
public sealed class StorePageModel(StorePageReader pages) : PageModel
{
    public new StorePageDetails Content { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken ct)
    {
        if (await pages.FindAsync(slug, ct) is not { } page)
        {
            return NotFound();
        }

        Content = page;
        return Page();
    }
}
