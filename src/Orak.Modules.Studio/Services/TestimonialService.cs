using Microsoft.EntityFrameworkCore;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Studio.Services;

/// <summary>What customers said, as the staff edits it.</summary>
public sealed class TestimonialService(OrakDbContext db, IPermissionGuard guard, StudioStore store)
{
    public async Task<Result<IReadOnlyList<StudioListItem>>> ListAsync(CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied
            ? Result.Failure<IReadOnlyList<StudioListItem>>(denied.Error!)
            : Result.Success<IReadOnlyList<StudioListItem>>(await StudioStore.Ordered(db.Set<Testimonial>().AsNoTracking())
                .Select(t => new StudioListItem(t.Id, t.Author, t.Occasion, null, t.IsShown, null))
                .ToListAsync(ct));

    public async Task<Result<TestimonialInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<TestimonialInput>(denied.Error!);
        }

        var input = await db.Set<Testimonial>().AsNoTracking().Where(t => t.Id == id)
            .Select(t => new TestimonialInput { Author = t.Author, Occasion = t.Occasion, Body = t.Body, IsShown = t.IsShown })
            .SingleOrDefaultAsync(ct);
        return input is null ? Result.Failure<TestimonialInput>(StudioErrors.NotFound) : Result.Success(input);
    }

    /// <param name="id">Null for a new one.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<Guid>> SaveAsync(Guid? id, TestimonialInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var fields = new StudioFields();
        var author = fields.Required(input.Author, StudioText.TitleMaxLength, nameof(input.Author));
        var occasion = fields.Text(input.Occasion, StudioText.TitleMaxLength, nameof(input.Occasion));
        var body = fields.Required(input.Body, StudioText.LongTextMaxLength, nameof(input.Body));
        return fields.Error is { } error
            ? Result.Failure<Guid>(error)
            : await store.SaveAsync<Testimonial>(
                id, t => t.Apply(author, occasion, body, input.IsShown), _ => ([], nameof(input.Author)), path: null, ct);
    }

    public async Task<Result> PlaceAsync(Guid id, int place, CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied ? denied : await store.PlaceAsync<Testimonial>(id, place, ct);

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct) =>
        guard.Require(Permission.DeleteCatalog) is { IsSuccess: false } denied ? denied : await store.DeleteAsync<Testimonial>(id, ct);
}
