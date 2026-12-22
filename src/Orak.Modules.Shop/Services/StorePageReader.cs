using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Services;

/// <summary>What visitors see of the text pages: the published ones.</summary>
public sealed class StorePageReader(OrakDbContext db)
{
    /// <summary>The addresses of the pages a shop needs before it takes orders; both are in the starter template.</summary>
    public const string TermsSlug = "terms";

    /// <inheritdoc cref="TermsSlug"/>
    public const string ReturnsSlug = "returns";

    private IQueryable<StorePage> Pages => Published(db);

    internal static IQueryable<StorePage> Published(OrakDbContext db) =>
        db.Set<StorePage>().AsNoTracking().Where(p => p.Status == PublishStatus.Published);

    public Task<StorePageDetails?> FindAsync(string slug, CancellationToken ct) =>
        Pages.Where(p => p.Slug == slug)
            .Select(p => new StorePageDetails(p.Title, p.Slug, p.BodyHtml, p.SeoTitle, p.SeoDescription))
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<StorePageLink>> ListFooterAsync(CancellationToken ct) =>
        await Pages.Where(p => p.ShowInFooter)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => new StorePageLink(p.Title, p.Slug))
            .ToListAsync(ct);
}

/// <param name="BodyHtml">Sanitized.</param>
public sealed record StorePageDetails(
    string Title, string Slug, string? BodyHtml, string? SeoTitle, string? SeoDescription);

public sealed record StorePageLink(string Title, string Slug);
