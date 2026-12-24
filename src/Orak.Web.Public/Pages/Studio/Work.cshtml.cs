using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Studio.Services;

namespace Orak.Web.Public.Pages.Studio;

[OutputCache(PolicyName = PageCachePolicy.Plain)]
public sealed class WorkModel(StudioSiteReader site) : PageModel
{
    public WorkDetails Work { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken ct)
    {
        if (await site.FindWorkAsync(slug, ct) is not { } work)
        {
            return NotFound();
        }

        Work = work;
        return Page();
    }
}
