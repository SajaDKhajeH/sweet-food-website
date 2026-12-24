using Microsoft.EntityFrameworkCore;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Studio.Services;

/// <summary>The people on the page about the studio, as the staff edits them.</summary>
public sealed class TeamService(OrakDbContext db, IPermissionGuard guard, StudioStore store)
{
    public async Task<Result<IReadOnlyList<StudioListItem>>> ListAsync(CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied
            ? Result.Failure<IReadOnlyList<StudioListItem>>(denied.Error!)
            : Result.Success<IReadOnlyList<StudioListItem>>(await StudioStore.Ordered(db.Set<TeamMember>().AsNoTracking())
                .Select(m => new StudioListItem(m.Id, m.Name, m.Role, null, m.IsShown, m.PhotoMediaId))
                .ToListAsync(ct));

    public async Task<Result<TeamMemberInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<TeamMemberInput>(denied.Error!);
        }

        var input = await db.Set<TeamMember>().AsNoTracking().Where(m => m.Id == id)
            .Select(m => new TeamMemberInput { Name = m.Name, Role = m.Role, PhotoMediaId = m.PhotoMediaId, IsShown = m.IsShown })
            .SingleOrDefaultAsync(ct);
        return input is null ? Result.Failure<TeamMemberInput>(StudioErrors.NotFound) : Result.Success(input);
    }

    /// <param name="id">Null for a new one.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<Guid>> SaveAsync(Guid? id, TeamMemberInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var fields = new StudioFields();
        var name = fields.Required(input.Name, StudioText.TitleMaxLength, nameof(input.Name));
        var role = fields.Text(input.Role, StudioText.TitleMaxLength, nameof(input.Role));
        return fields.Error is { } error
            ? Result.Failure<Guid>(error)
            : await store.SaveAsync<TeamMember>(
                id,
                m => m.Apply(name, role, input.PhotoMediaId, input.IsShown),
                m => (m.PhotoMediaId is { } photo ? [photo] : [], nameof(input.PhotoMediaId)),
                path: null,
                ct);
    }

    public async Task<Result> PlaceAsync(Guid id, int place, CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied ? denied : await store.PlaceAsync<TeamMember>(id, place, ct);

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct) =>
        guard.Require(Permission.DeleteCatalog) is { IsSuccess: false } denied ? denied : await store.DeleteAsync<TeamMember>(id, ct);
}
