using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Studio.Services;

/// <summary>The film archive of the studio, as its staff handles it (STUDIO.md §5).</summary>
public sealed class FilmService(
    OrakDbContext db, IPermissionGuard guard, StudioStore store, FilmStore files, IOptions<StudioOptions> options)
{
    /// <summary>The largest file that can be uploaded.</summary>
    public long MaxBytes => files.MaxBytes;

    /// <summary>The video services whose players can be shown.</summary>
    public IReadOnlyList<string> EmbedHosts => [.. options.Value.AllowedEmbedHosts];

    /// <summary>For whoever edits films, and for whoever chooses some for a customer.</summary>
    public async Task<Result<IReadOnlyList<FilmItem>>> ListAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } && guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<FilmItem>>(denied.Error!);
        }

        return Result.Success<IReadOnlyList<FilmItem>>(await StudioStore.Ordered(db.Set<Film>().AsNoTracking())
            .Select(f => new FilmItem(
                f.Id,
                f.Title,
                f.OfferingId,
                db.Set<Offering>().Where(o => o.Id == f.OfferingId).Select(o => o.Title).FirstOrDefault(),
                f.Source,
                f.DurationSeconds,
                f.CoverMediaId,
                f.IsPublic,
                db.Set<ViewingLinkFilm>().Count(l => l.FilmId == f.Id),
                db.Set<ViewingLinkFilm>().Where(l => l.FilmId == f.Id).Sum(l => (int?)l.ViewCount) ?? 0))
            .ToListAsync(ct));
    }

    public async Task<Result<FilmInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<FilmInput>(denied.Error!);
        }

        var film = await db.Set<Film>().AsNoTracking().SingleOrDefaultAsync(f => f.Id == id, ct);
        return film is null
            ? Result.Failure<FilmInput>(StudioErrors.NotFound)
            : Result.Success(new FilmInput
            {
                Title = film.Title,
                Description = film.Description,
                OfferingId = film.OfferingId,
                Source = film.Source,
                File = film.FileId is { } file ? new FilmFile(file, film.FileBytes ?? 0, film.DurationSeconds) : null,
                EmbedAddress = film.EmbedAddress,
                CoverMediaId = film.CoverMediaId,
                IsPublic = film.IsPublic,
            });
    }

    /// <summary>Keeps a file for a film that is saved within a day.</summary>
    public async Task<Result<FilmFile>> UploadAsync(Stream content, CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied
            ? Result.Failure<FilmFile>(denied.Error!)
            : await files.SaveAsync(content, ct);

    /// <param name="id">Null for a new one.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<Guid>> SaveAsync(Guid? id, FilmInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var fields = new StudioFields();
        var title = fields.Required(input.Title, StudioText.TitleMaxLength, nameof(input.Title));
        var description = fields.Text(input.Description, StudioText.TextMaxLength, nameof(input.Description));
        if (input.OfferingId is { } offering && !await db.Set<Offering>().AnyAsync(o => o.Id == offering, ct))
        {
            fields.Fail(StudioErrors.ChoiceInvalid, nameof(input.OfferingId));
        }

        fields.Choice(input.Source, nameof(input.Source));
        FilmFile? file = null;
        string? address = null;
        if (input.Source == FilmSource.File)
        {
            // Only the id is taken from the form.
            file = input.File is { } sent ? files.Find(sent.Id) : null;
            if (file is null)
            {
                fields.Fail(StudioErrors.FilmMissing, nameof(input.File));
            }
        }
        else
        {
            address = EmbedAddress.Read(
                fields.Text(input.EmbedAddress, StudioText.LongTextMaxLength, nameof(input.EmbedAddress)), options.Value.AllowedEmbedHosts);
            if (address is null)
            {
                fields.Fail(StudioErrors.EmbedInvalid, nameof(input.EmbedAddress));
            }
        }

        if (id is not null && !input.IsPublic && await IsOnSiteAsync(id.Value, ct))
        {
            fields.Fail(StudioErrors.FilmIsOnSite, nameof(input.IsPublic));
        }

        if (fields.Error is { } error)
        {
            return Result.Failure<Guid>(error);
        }

        var values = new FilmValues(
            title, description, input.OfferingId, input.Source, file?.Id, file?.Bytes, address, file?.DurationSeconds, input.CoverMediaId, input.IsPublic);
        return await store.SaveAsync<Film>(
            id,
            film => film.Apply(values),
            film => (film.CoverMediaId is { } cover ? [cover] : [], nameof(input.CoverMediaId)),
            path: null,
            ct);
    }

    public async Task<Result> PlaceAsync(Guid id, int place, CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied ? denied : await store.PlaceAsync<Film>(id, place, ct);

    /// <summary>Takes it off the site and out of every link as well; the file goes with the next cleanup.</summary>
    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct) =>
        guard.Require(Permission.DeleteCatalog) is { IsSuccess: false } denied
            ? denied
            : await store.DeleteAsync<Film>(id, ct, async () =>
            {
                await db.Set<PortfolioItem>().Where(p => p.FilmId == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.FilmId, (Guid?)null), ct);
                await db.Set<StudioSettings>().Where(p => p.ShowreelFilmId == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.ShowreelFilmId, (Guid?)null), ct);
                await db.Set<ViewingLinkFilm>().Where(l => l.FilmId == id).ExecuteDeleteAsync(ct);
            });

    /// <summary>The file itself, for the staff to look at.</summary>
    public async Task<Result<Stream>> OpenAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied)
        {
            return Result.Failure<Stream>(denied.Error!);
        }

        var file = await db.Set<Film>().Where(f => f.Id == id).Select(f => f.FileId).SingleOrDefaultAsync(ct);
        return file is { } name && files.OpenRead(name) is { } stream
            ? Result.Success(stream)
            : Result.Failure<Stream>(StudioErrors.NotFound);
    }

    private async Task<bool> IsOnSiteAsync(Guid id, CancellationToken ct) =>
        await db.Set<PortfolioItem>().AnyAsync(p => p.FilmId == id, ct) || await db.Set<StudioSettings>().AnyAsync(s => s.ShowreelFilmId == id, ct);
}
