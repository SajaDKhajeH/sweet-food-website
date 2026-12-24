using Microsoft.EntityFrameworkCore;
using Orak.Persistence;

namespace Orak.Modules.Studio.Services;

/// <summary>Lists every page of the studio that visitors can see, newest change first.</summary>
public sealed class StudioSitemapReader(OrakDbContext db, StudioSiteReader site)
{
    /// <summary>A sitemap may hold 50,000 addresses.</summary>
    private const int Max = 20_000;

    public async Task<StudioSitemap> GetAsync(CancellationToken ct) => new(
        await StudioSiteReader.PublishedOfferings(db).OrderByDescending(o => o.UpdatedAt ?? o.CreatedAt).Take(Max)
            .Select(o => new StudioSitemapEntry(o.Slug, o.UpdatedAt ?? o.CreatedAt)).ToListAsync(ct),
        await StudioSiteReader.PublishedWorks(db).OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt).Take(Max)
            .Select(p => new StudioSitemapEntry(p.Slug, p.UpdatedAt ?? p.CreatedAt)).ToListAsync(ct),
        (await site.GetFrameAsync(ct)).HasAbout);
}
