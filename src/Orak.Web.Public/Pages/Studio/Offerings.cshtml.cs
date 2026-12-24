using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Studio.Services;

namespace Orak.Web.Public.Pages.Studio;

[OutputCache(PolicyName = PageCachePolicy.Plain)]
public sealed class OfferingsModel(StudioSiteReader site) : PageModel
{
    public IReadOnlyList<OfferingCard> Offerings { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Offerings = await site.ListOfferingsAsync(ct);
        return Offerings.Count == 0 ? NotFound() : Page();
    }
}
