using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Services;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Studio.Services;

/// <summary>The public works of the studio, as its staff edits them.</summary>
public sealed class PortfolioService(OrakDbContext db, IPermissionGuard guard, StudioStore store)
{
    public async Task<Result<IReadOnlyList<StudioListItem>>> ListAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<StudioListItem>>(denied.Error!);
        }

        return Result.Success<IReadOnlyList<StudioListItem>>(await StudioStore.Ordered(db.Set<PortfolioItem>().AsNoTracking())
            .Select(p => new StudioListItem(
                p.Id,
                p.Title,
                db.Set<Offering>().Where(o => o.Id == p.OfferingId).Select(o => o.Title).FirstOrDefault(),
                p.Status,
                p.Status == PublishStatus.Published,
                p.Images.OrderBy(i => i.SortOrder).Select(i => (Guid?)i.MediaAssetId).FirstOrDefault()))
            .ToListAsync(ct));
    }

    public async Task<Result<PortfolioItemInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<PortfolioItemInput>(denied.Error!);
        }

        var item = await db.Set<PortfolioItem>().AsNoTracking().Include(p => p.Images).SingleOrDefaultAsync(p => p.Id == id, ct);
        return item is null
            ? Result.Failure<PortfolioItemInput>(StudioErrors.NotFound)
            : Result.Success(new PortfolioItemInput
            {
                Title = item.Title,
                Slug = item.Slug,
                OfferingId = item.OfferingId,
                Summary = item.Summary,
                BodyHtml = item.BodyHtml,
                Place = item.Place,
                DateText = item.DateText,
                FilmId = item.FilmId,
                IsFeatured = item.IsFeatured,
                ImageIds = [.. item.Images.OrderBy(i => i.SortOrder).Select(i => i.MediaAssetId)],
                Status = item.Status,
                SeoTitle = item.SeoTitle,
                SeoDescription = item.SeoDescription,
            });
    }

    /// <param name="id">Null for a new one.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<Guid>> SaveAsync(Guid? id, PortfolioItemInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var fields = new StudioFields();
        var title = fields.Required(input.Title, StudioText.TitleMaxLength, nameof(input.Title));
        var summary = fields.Text(input.Summary, StudioText.TextMaxLength, nameof(input.Summary));
        var place = fields.Text(input.Place, StudioText.ShortMaxLength, nameof(input.Place));
        var date = fields.Text(input.DateText, StudioText.ShortMaxLength, nameof(input.DateText));
        var images = input.ImageIds.Distinct().ToList();
        if (images.Count > PortfolioItemInput.MaxImages)
        {
            fields.Fail(StudioErrors.TooManyImages, nameof(input.ImageIds));
        }
        else if (images.Count == 0 && input.Status == PublishStatus.Published)
        {
            fields.Fail(StudioErrors.ImageRequired, nameof(input.ImageIds));
        }

        if (input.OfferingId is { } offering && !await db.Set<Offering>().AnyAsync(o => o.Id == offering, ct))
        {
            fields.Fail(StudioErrors.ChoiceInvalid, nameof(input.OfferingId));
        }

        if (input.FilmId is { } film && !await db.Set<Film>().AnyAsync(f => f.Id == film && f.IsPublic, ct))
        {
            fields.Fail(StudioErrors.FilmNotPublic, nameof(input.FilmId));
        }

        var body = fields.Html(input.BodyHtml, nameof(input.BodyHtml));
        var slug = fields.Slug(input.Slug, title, nameof(input.Slug));
        fields.Choice(input.Status, nameof(input.Status));
        var values = new PortfolioItemValues(
            title,
            slug,
            input.OfferingId,
            summary,
            body,
            place,
            date,
            input.FilmId,
            input.IsFeatured,
            images,
            input.Status,
            fields.Text(input.SeoTitle, StudioText.TitleMaxLength, nameof(input.SeoTitle)),
            fields.Text(input.SeoDescription, StudioText.TextMaxLength, nameof(input.SeoDescription)));
        return fields.Error is { } error
            ? Result.Failure<Guid>(error)
            : await store.SaveAsync<PortfolioItem>(
                id,
                item => item.Apply(values),
                _ => ([.. images, .. RichText.ImageIds(body)], nameof(input.ImageIds)),
                StudioPath.Work,
                ct,
                items => items.Include(p => p.Images));
    }

    public async Task<Result> PlaceAsync(Guid id, int place, CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied ? denied : await store.PlaceAsync<PortfolioItem>(id, place, ct);

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct) =>
        guard.Require(Permission.DeleteCatalog) is { IsSuccess: false } denied ? denied : await store.DeleteAsync<PortfolioItem>(id, ct);
}
