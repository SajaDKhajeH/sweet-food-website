using Microsoft.EntityFrameworkCore;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Studio.Services;

/// <summary>The common questions, as the staff edits them.</summary>
public sealed class CommonQuestionService(OrakDbContext db, IPermissionGuard guard, StudioStore store)
{
    public async Task<Result<IReadOnlyList<StudioListItem>>> ListAsync(CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied
            ? Result.Failure<IReadOnlyList<StudioListItem>>(denied.Error!)
            : Result.Success<IReadOnlyList<StudioListItem>>(await StudioStore.Ordered(db.Set<CommonQuestion>().AsNoTracking())
                .Select(q => new StudioListItem(q.Id, q.Question, null, null, q.IsShown, null))
                .ToListAsync(ct));

    public async Task<Result<CommonQuestionInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<CommonQuestionInput>(denied.Error!);
        }

        var input = await db.Set<CommonQuestion>().AsNoTracking().Where(q => q.Id == id)
            .Select(q => new CommonQuestionInput { Question = q.Question, Answer = q.Answer, IsShown = q.IsShown })
            .SingleOrDefaultAsync(ct);
        return input is null ? Result.Failure<CommonQuestionInput>(StudioErrors.NotFound) : Result.Success(input);
    }

    /// <param name="id">Null for a new one.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<Guid>> SaveAsync(Guid? id, CommonQuestionInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var fields = new StudioFields();
        var question = fields.Required(input.Question, StudioText.TitleMaxLength, nameof(input.Question));
        var answer = fields.Required(input.Answer, StudioText.LongTextMaxLength, nameof(input.Answer));
        return fields.Error is { } error
            ? Result.Failure<Guid>(error)
            : await store.SaveAsync<CommonQuestion>(
                id, q => q.Apply(question, answer, input.IsShown), _ => ([], nameof(input.Question)), path: null, ct);
    }

    public async Task<Result> PlaceAsync(Guid id, int place, CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied ? denied : await store.PlaceAsync<CommonQuestion>(id, place, ct);

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct) =>
        guard.Require(Permission.DeleteCatalog) is { IsSuccess: false } denied ? denied : await store.DeleteAsync<CommonQuestion>(id, ct);
}
