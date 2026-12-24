using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public.Pages.Studio;

[OutputCache(PolicyName = PageCachePolicy.Plain)]
public sealed class AboutModel(StudioSiteReader site, ITenantContext tenantContext) : StudioPageModel(tenantContext)
{
    public StudioAbout About { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        About = await site.GetAboutAsync(ct);
        return About.BodyHtml is null && About.Team.Count == 0 ? NotFound() : Page();
    }
}
