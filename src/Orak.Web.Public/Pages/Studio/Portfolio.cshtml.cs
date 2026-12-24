using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Studio.Services;

namespace Orak.Web.Public.Pages.Studio;

[OutputCache(PolicyName = PageCachePolicy.Portfolio)]
public sealed class PortfolioModel(StudioSiteReader site) : PageModel
{
    public int PageNumber { get; private set; } = 1;

    public WorkPage Works { get; private set; } = null!;

    public int PageCount => (int)Math.Ceiling(Works.TotalCount / (double)StudioSiteReader.PageSize);

    // "page" is also a route value of Razor Pages, so the source is named.
    public async Task<IActionResult> OnGetAsync(
        [FromQuery(Name = StudioAddress.ServiceName)] string? service, [FromQuery(Name = StudioAddress.PageName)] int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || page < 1 || await site.ListWorksAsync(string.IsNullOrEmpty(service) ? null : service, page, ct) is not { Items.Count: > 0 } works)
        {
            return NotFound();
        }

        (Works, PageNumber) = (works, page);
        return Page();
    }
}
