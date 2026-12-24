using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Services;

/// <summary>What visitors see of a studio: what is published or shown, and films only when they are public.</summary>
public sealed class StudioSiteReader(OrakDbContext db, IMediaReader media, FilmStore files, ITenantCache cache, ITenantContext tenantContext)
{
    public const int PageSize = 12;
    private const int HomeOfferings = 6;
    private const int HomeWorks = 7;
    private const int HomeTestimonials = 6;
    private const int MoreWorks = 3;

    private StudioFrame? _frame;

    private IQueryable<Offering> Offerings => PublishedOfferings(db);

    private IQueryable<PortfolioItem> Works => PublishedWorks(db);

    internal static IQueryable<Offering> PublishedOfferings(OrakDbContext db) =>
        db.Set<Offering>().AsNoTracking().Where(o => o.Status == PublishStatus.Published);

    internal static IQueryable<PortfolioItem> PublishedWorks(OrakDbContext db) =>
        db.Set<PortfolioItem>().AsNoTracking().Where(p => p.Status == PublishStatus.Published);

    /// <summary>Read once, however many parts of a page need it.</summary>
    public async Task<StudioFrame> GetFrameAsync(CancellationToken ct) => _frame ??= await cache.GetOrReadAsync(
        "studio-frame",
        async token => new StudioFrame(
            Elsewhere(await db.Set<StudioSettings>().Select(s => s.IsBookingFromSystem ? s.SystemBookingAddress : s.BookingAddress).SingleOrDefaultAsync(token)),
            await StudioStore.Ordered(Offerings).Select(o => new StudioLinkTo(o.Title, o.Slug)).ToListAsync(token),
            await Works.AnyAsync(token),
            await db.Set<StudioSettings>().AnyAsync(s => s.AboutHtml != null, token) || await db.Set<TeamMember>().AnyAsync(m => m.IsShown, token)),
        ct);

    /// <returns>Null for an address of this site: its button would lead back to where the visitor is.</returns>
    private string? Elsewhere(string? address) =>
        address is not null && tenantContext.Tenant?.PrimaryHost is { } own && WithoutWww(new Uri(address).IdnHost).Equals(WithoutWww(own), StringComparison.OrdinalIgnoreCase)
            ? null
            : address;

    private static string WithoutWww(string host) => host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;

    /// <returns>Null while there is neither a service nor a work to show.</returns>
    public async Task<StudioHome?> GetHomeAsync(CancellationToken ct)
    {
        var settings = await db.Set<StudioSettings>().AsNoTracking().SingleOrDefaultAsync(ct);
        var offerings = await StudioStore.Ordered(Offerings).Take(HomeOfferings).ToListAsync(ct);
        var works = await Works.OrderByDescending(p => p.IsFeatured).ThenBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Include(p => p.Images).Take(HomeWorks).ToListAsync(ct);
        if (offerings.Count + works.Count == 0)
        {
            return null;
        }

        var testimonials = await StudioStore.Ordered(db.Set<Testimonial>().Where(t => t.IsShown)).Take(HomeTestimonials)
            .Select(t => new TestimonialCard(t.Author, t.Occasion, t.Body)).ToListAsync(ct);
        var images = await FindAsync([settings?.HeroMediaId, .. offerings.Select(o => o.CoverMediaId)], ct);
        return new StudioHome(
            settings?.HeroTitle,
            settings?.HeroText,
            Of(images, settings?.HeroMediaId),
            StudioFigures.Read(settings?.FiguresJson),
            Cards(offerings, images),
            await CardsAsync(works, ct),
            settings?.ShowreelFilmId is { } film ? await FindFilmAsync(film, ct) : null,
            testimonials,
            await ListQuestionsAsync(ct));
    }

    public async Task<IReadOnlyList<OfferingCard>> ListOfferingsAsync(CancellationToken ct)
    {
        var offerings = await StudioStore.Ordered(Offerings).ToListAsync(ct);
        return Cards(offerings, await FindAsync(offerings.Select(o => o.CoverMediaId), ct));
    }

    public async Task<OfferingDetails?> FindOfferingAsync(string slug, CancellationToken ct)
    {
        if (await Offerings.SingleOrDefaultAsync(o => o.Slug == slug, ct) is not { } offering)
        {
            return null;
        }

        var works = await StudioStore.Ordered(Works.Where(p => p.OfferingId == offering.Id))
            .Include(p => p.Images).Take(HomeOfferings).ToListAsync(ct);
        return new OfferingDetails(
            offering.Id,
            offering.Title,
            offering.Slug,
            offering.Summary,
            offering.BodyHtml,
            offering.PriceText,
            Of(await FindAsync([offering.CoverMediaId], ct), offering.CoverMediaId),
            await CardsAsync(works, ct),
            offering.SeoTitle,
            offering.SeoDescription);
    }

    /// <param name="offeringSlug">Null for every service; an unknown one finds nothing.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Null for a service that does not exist.</returns>
    public async Task<WorkPage?> ListWorksAsync(string? offeringSlug, int page, CancellationToken ct)
    {
        var offerings = await StudioStore.Ordered(Offerings.Where(o => Works.Any(p => p.OfferingId == o.Id)))
            .Select(o => new { o.Id, Link = new StudioLinkTo(o.Title, o.Slug) }).ToListAsync(ct);
        var chosen = offeringSlug is null ? null : offerings.Find(o => o.Link.Slug == offeringSlug);
        if (offeringSlug is not null && chosen is null)
        {
            return null;
        }

        var works = chosen is null ? Works : Works.Where(p => p.OfferingId == chosen.Id);
        var total = await works.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        var rows = skip >= total
            ? []
            : await StudioStore.Ordered(works).Skip((int)skip).Take(PageSize).Include(p => p.Images).ToListAsync(ct);
        return new WorkPage(await CardsAsync(rows, ct), total, [.. offerings.Select(o => o.Link)], chosen?.Link);
    }

    public async Task<WorkDetails?> FindWorkAsync(string slug, CancellationToken ct)
    {
        if (await Works.Include(p => p.Images).SingleOrDefaultAsync(p => p.Slug == slug, ct) is not { } work)
        {
            return null;
        }

        var offering = await Offerings.Where(o => o.Id == work.OfferingId)
            .Select(o => new StudioLinkTo(o.Title, o.Slug)).SingleOrDefaultAsync(ct);
        var more = await Works.Where(p => p.Id != work.Id)
            .OrderByDescending(p => p.OfferingId == work.OfferingId).ThenBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Include(p => p.Images).Take(MoreWorks).ToListAsync(ct);
        var ids = work.Images.OrderBy(i => i.SortOrder).Select(i => i.MediaAssetId).ToList();
        var images = await media.FindAsync(ids, ct);
        return new WorkDetails(
            work.Title,
            work.Slug,
            offering,
            work.Summary,
            work.BodyHtml,
            work.Place,
            work.DateText,
            work.FilmId is { } film ? await FindFilmAsync(film, ct) : null,
            [.. ids.Select(images.GetValueOrDefault).OfType<MediaImage>()],
            await CardsAsync(more, ct),
            work.SeoTitle,
            work.SeoDescription);
    }

    public async Task<StudioAbout> GetAboutAsync(CancellationToken ct)
    {
        var settings = await db.Set<StudioSettings>().AsNoTracking().SingleOrDefaultAsync(ct);
        var team = await StudioStore.Ordered(db.Set<TeamMember>().AsNoTracking().Where(m => m.IsShown)).ToListAsync(ct);
        var images = await FindAsync([settings?.AboutMediaId, .. team.Select(m => m.PhotoMediaId)], ct);
        return new StudioAbout(
            settings?.AboutHtml,
            Of(images, settings?.AboutMediaId),
            StudioFigures.Read(settings?.FiguresJson),
            [.. team.Select(m => new TeamMemberCard(m.Name, m.Role, Of(images, m.PhotoMediaId)))]);
    }

    public async Task<IReadOnlyList<QuestionAnswer>> ListQuestionsAsync(CancellationToken ct) =>
        await StudioStore.Ordered(db.Set<CommonQuestion>().Where(q => q.IsShown))
            .Select(q => new QuestionAnswer(q.Question, q.Answer)).ToListAsync(ct);

    /// <summary>The services a request can be about.</summary>
    public async Task<IReadOnlyList<OfferingChoice>> ListChoicesAsync(CancellationToken ct) =>
        await StudioStore.Ordered(Offerings).Select(o => new OfferingChoice(o.Id, o.Title)).ToListAsync(ct);

    /// <returns>The file of a film, for the caller to dispose; null unless every visitor may see it.</returns>
    public async Task<Stream?> OpenPublicFilmAsync(Guid id, CancellationToken ct) =>
        await db.Set<Film>().Where(f => f.Id == id && f.IsPublic).Select(f => f.FileId).SingleOrDefaultAsync(ct) is { } file
            ? files.OpenRead(file)
            : null;

    private async Task<PublicFilm?> FindFilmAsync(Guid id, CancellationToken ct) =>
        await db.Set<Film>().AsNoTracking().SingleOrDefaultAsync(f => f.Id == id && f.IsPublic, ct) is { } film
            ? new PublicFilm(
                film.Id,
                film.Title,
                film.Description,
                film.DurationSeconds,
                Of(await FindAsync([film.CoverMediaId], ct), film.CoverMediaId),
                film.EmbedAddress is { } address ? EmbedAddress.For(address, string.Empty) : null)
            : null;

    private async Task<IReadOnlyDictionary<Guid, MediaImage>> FindAsync(IEnumerable<Guid?> ids, CancellationToken ct) =>
        await media.FindAsync([.. ids.OfType<Guid>().Distinct()], ct);

    private static MediaImage? Of(IReadOnlyDictionary<Guid, MediaImage> images, Guid? id) => id is { } known ? images.GetValueOrDefault(known) : null;

    private static IReadOnlyList<OfferingCard> Cards(IEnumerable<Offering> offerings, IReadOnlyDictionary<Guid, MediaImage> images) =>
        [.. offerings.Select(o => new OfferingCard(o.Id, o.Title, o.Slug, o.Summary, o.PriceText, Of(images, o.CoverMediaId)))];

    private async Task<IReadOnlyList<WorkCard>> CardsAsync(IReadOnlyList<PortfolioItem> works, CancellationToken ct)
    {
        var titles = works.Count == 0 ? [] : await Offerings.Select(o => new { o.Id, o.Title }).ToDictionaryAsync(o => o.Id, o => o.Title, ct);
        var images = await FindAsync(works.Select(CoverOf), ct);
        return
        [
            .. works.Select(p => new WorkCard(
                p.Title,
                p.Slug,
                p.OfferingId is { } offering ? titles.GetValueOrDefault(offering) : null,
                p.Place,
                Of(images, CoverOf(p)),
                p.Images.Count,
                p.FilmId is not null)),
        ];

        static Guid? CoverOf(PortfolioItem work) => work.Images.OrderBy(i => i.SortOrder).FirstOrDefault()?.MediaAssetId;
    }
}
