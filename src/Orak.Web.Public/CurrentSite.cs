using Orak.Modules.Content.Services;

namespace Orak.Web.Public;

/// <summary>The site of this request, read once however many parts of the page ask for it.</summary>
public sealed class CurrentSite(ISiteProfileReader sites)
{
    private SiteProfile? _site;

    public async Task<SiteProfile> GetAsync(CancellationToken ct) => _site ??= await sites.GetAsync(ct);
}
