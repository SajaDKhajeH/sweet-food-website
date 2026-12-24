using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Studio.Services;

namespace Orak.Web.Public.Pages.Studio;

[OutputCache(PolicyName = PageCachePolicy.Plain)]
public sealed class OfferingModel(StudioSiteReader site) : PageModel
{
    public OfferingDetails Offering { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken ct)
    {
        if (await site.FindOfferingAsync(slug, ct) is not { } offering)
        {
            return NotFound();
        }

        Offering = offering;
        return Page();
    }
}
