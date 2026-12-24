using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.StarterContent;
using Orak.Persistence;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Services;

/// <summary>What visitors see of the text pages: the published ones.</summary>
public sealed class StorePageReader(OrakDbContext db, ITenantCache cache)
{
    /// <summary>The addresses of the pages a shop needs before it takes orders; both are in the starter template.</summary>
    public const string TermsSlug = "terms";

    /// <inheritdoc cref="TermsSlug"/>
    public const string ReturnsSlug = "returns";

    // What every shop has says something about the shop; the pages it writes itself help to choose.
    private static readonly HashSet<string> StarterSlugs = [.. StorePageStarter.ReadAll(hasFabric: true, hasClothing: false).Select(p => p.Slug)];

    private IReadOnlyList<PageRow>? _pages;

    private IQueryable<StorePage> Pages => Published(db);

    internal static IQueryable<StorePage> Published(OrakDbContext db) =>
        db.Set<StorePage>().AsNoTracking().Where(p => p.Status == PublishStatus.Published);

    public Task<StorePageDetails?> FindAsync(string slug, CancellationToken ct) =>
        Pages.Where(p => p.Slug == slug)
            .Select(p => new StorePageDetails(p.Title, p.Slug, p.BodyHtml, p.SeoTitle, p.SeoDescription))
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<StorePageLink>> ListFooterAsync(CancellationToken ct) =>
        [.. (await RowsAsync(ct)).Where(p => p.ShowInFooter).Select(p => p.Link)];

    /// <returns>Of the pages in the footer those the shop has written besides the ones it began with.</returns>
    public async Task<IReadOnlyList<StorePageLink>> ListGuidesAsync(CancellationToken ct) =>
        [.. (await ListFooterAsync(ct)).Where(p => !StarterSlugs.Contains(p.Slug))];

    /// <returns>Null while the page is not published.</returns>
    public async Task<StorePageLink?> FindReturnsAsync(CancellationToken ct) =>
        (await RowsAsync(ct)).Select(p => p.Link).FirstOrDefault(p => p.Slug == ReturnsSlug);

    /// <summary>Read once, however many parts of a page have links.</summary>
    private async Task<IReadOnlyList<PageRow>> RowsAsync(CancellationToken ct) =>
        _pages ??= await cache.GetOrReadAsync(
            "store-pages",
            token => Pages.OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
                .Select(p => new PageRow(new StorePageLink(p.Title, p.Slug), p.ShowInFooter))
                .ToListAsync(token),
            ct);

    private sealed record PageRow(StorePageLink Link, bool ShowInFooter);
}

/// <param name="BodyHtml">Sanitized.</param>
public sealed record StorePageDetails(
    string Title, string Slug, string? BodyHtml, string? SeoTitle, string? SeoDescription);

public sealed record StorePageLink(string Title, string Slug);
