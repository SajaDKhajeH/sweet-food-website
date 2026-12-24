using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Services;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Studio.Services;

/// <summary>What the studio does, as its staff edits it.</summary>
public sealed class OfferingService(OrakDbContext db, IPermissionGuard guard, StudioStore store)
{
    public async Task<Result<IReadOnlyList<StudioListItem>>> ListAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<StudioListItem>>(denied.Error!);
        }

        return Result.Success<IReadOnlyList<StudioListItem>>(await StudioStore.Ordered(db.Set<Offering>().AsNoTracking())
            .Select(o => new StudioListItem(o.Id, o.Title, o.PriceText, o.Status, o.Status == PublishStatus.Published, o.CoverMediaId))
            .ToListAsync(ct));
    }

    /// <summary>To choose from in other forms, for whoever may edit those.</summary>
    public async Task<IReadOnlyList<OfferingChoice>> ListChoicesAsync(CancellationToken ct) =>
        await StudioStore.Ordered(db.Set<Offering>().AsNoTracking().Where(o => o.Status != PublishStatus.Archived))
            .Select(o => new OfferingChoice(o.Id, o.Title))
            .ToListAsync(ct);

    public async Task<Result<OfferingInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<OfferingInput>(denied.Error!);
        }

        var input = await db.Set<Offering>().AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OfferingInput
            {
                Title = o.Title,
                Slug = o.Slug,
                Summary = o.Summary,
                BodyHtml = o.BodyHtml,
                PriceText = o.PriceText,
                CoverMediaId = o.CoverMediaId,
                Status = o.Status,
                SeoTitle = o.SeoTitle,
                SeoDescription = o.SeoDescription,
            })
            .SingleOrDefaultAsync(ct);
        return input is null ? Result.Failure<OfferingInput>(StudioErrors.NotFound) : Result.Success(input);
    }

    /// <param name="id">Null for a new one.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<Guid>> SaveAsync(Guid? id, OfferingInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var fields = new StudioFields();
        var title = fields.Required(input.Title, StudioText.TitleMaxLength, nameof(input.Title));
        var summary = fields.Text(input.Summary, StudioText.TextMaxLength, nameof(input.Summary));
        var body = fields.Html(input.BodyHtml, nameof(input.BodyHtml));
        var price = fields.Text(input.PriceText, StudioText.TitleMaxLength, nameof(input.PriceText));
        var slug = fields.Slug(input.Slug, title, nameof(input.Slug));
        fields.Choice(input.Status, nameof(input.Status));
        var values = new OfferingValues(
            title,
            slug,
            summary,
            body,
            price,
            input.CoverMediaId,
            input.Status,
            fields.Text(input.SeoTitle, StudioText.TitleMaxLength, nameof(input.SeoTitle)),
            fields.Text(input.SeoDescription, StudioText.TextMaxLength, nameof(input.SeoDescription)));
        return fields.Error is { } error
            ? Result.Failure<Guid>(error)
            : await store.SaveAsync<Offering>(
                id,
                offering => offering.Apply(values),
                offering => ([.. offering.CoverMediaId is { } cover ? [cover] : Array.Empty<Guid>(), .. RichText.ImageIds(body)], nameof(input.CoverMediaId)),
                StudioPath.Offering,
                ct);
    }

    public async Task<Result> PlaceAsync(Guid id, int place, CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied ? denied : await store.PlaceAsync<Offering>(id, place, ct);

    /// <summary>Works, films and requests stay, without a service.</summary>
    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct) =>
        guard.Require(Permission.DeleteCatalog) is { IsSuccess: false } denied
            ? denied
            : await store.DeleteAsync<Offering>(id, ct, async () =>
            {
                await db.Set<PortfolioItem>().Where(p => p.OfferingId == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.OfferingId, (Guid?)null), ct);
                await db.Set<Film>().Where(f => f.OfferingId == id).ExecuteUpdateAsync(s => s.SetProperty(f => f.OfferingId, (Guid?)null), ct);
                await db.Set<StudioRequest>().Where(r => r.OfferingId == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.OfferingId, (Guid?)null), ct);
            });
}
