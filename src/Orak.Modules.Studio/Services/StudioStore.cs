using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Services;

/// <summary>
/// What the lists of a studio have in common: an order, pictures, a slug and a status. The services that use it have
/// checked who asks.
/// </summary>
public sealed class StudioStore(
    OrakDbContext db, IAuditService audit, IMediaUsageWriter mediaUsage, Redirects redirects, ICacheInvalidationPublisher cache)
{
    internal static IOrderedQueryable<T> Ordered<T>(IQueryable<T> items)
        where T : Entity, IPlaced => items.OrderBy(i => i.SortOrder).ThenBy(i => i.Id);

    /// <param name="id">Null for a new one, which goes to the end of the list.</param>
    /// <param name="apply">Writes the validated values into it.</param>
    /// <param name="images">What it shows then, and the field to complain about.</param>
    /// <param name="path">Of its page on the site, before the slug; null without one.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <param name="with">Loads what belongs to it.</param>
    internal async Task<Result<Guid>> SaveAsync<T>(
        Guid? id,
        Action<T> apply,
        Func<T, (IEnumerable<Guid> Ids, string Field)> images,
        string? path,
        CancellationToken ct,
        Func<IQueryable<T>, IQueryable<T>>? with = null)
        where T : Entity, ITenantOwned, IPlaced, new()
    {
        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        T item;
        if (id is null)
        {
            item = new T();
            item.PlaceAt((await db.Set<T>().MaxAsync(i => (int?)i.SortOrder, ct) ?? 0) + 1);
            db.Add(item);
        }
        else if (await (with?.Invoke(db.Set<T>()) ?? db.Set<T>()).SingleOrDefaultAsync(i => i.Id == id, ct) is { } existing)
        {
            item = existing;
        }
        else
        {
            return Result.Failure<Guid>(StudioErrors.NotFound);
        }

        var before = (item as IPublished) is { } old ? (old.Slug, old.Status) : default;
        apply(item);
        if (item is IPublished page)
        {
            if (await IsSlugTakenAsync<T>(page.Slug, item.Id, ct))
            {
                return Result.Failure<Guid>(StudioErrors.SlugTaken.For(nameof(IPublished.Slug)));
            }

            if (id is not null && before.Status != PublishStatus.Draft && before.Slug != page.Slug)
            {
                // Visitors and search engines may know it.
                await redirects.AddMoveAsync(path + before.Slug, path + page.Slug, ct);
            }

            if (id is null || before.Status != page.Status)
            {
                audit.Record(new AuditEntry(
                    "StudioContent.StatusChanged",
                    typeof(T).Name,
                    item.Id,
                    new Dictionary<string, string>
                    {
                        ["name"] = item.Label,
                        ["from"] = id is null ? "-" : before.Status.ToString(),
                        ["to"] = page.Status.ToString(),
                    }));
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (shown, field) = images(item);
        if (!await mediaUsage.SetAsync(typeof(T).Name, item.Id, shown, ct))
        {
            return Result.Failure<Guid>(StudioErrors.ImageNotFound.For(field));
        }

        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException) when (item is IPublished)
        {
            // Somebody else may have taken the slug since it was checked.
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            if (await IsSlugTakenAsync<T>(((IPublished)item).Slug, item.Id, ct))
            {
                return Result.Failure<Guid>(StudioErrors.SlugTaken.For(nameof(IPublished.Slug)));
            }

            throw;
        }

        return Result.Success(item.Id);
    }

    /// <summary>Puts it at a place of the list and moves the others.</summary>
    /// <param name="id">What to move.</param>
    /// <param name="place">Counted from 0; the nearest one there is.</param>
    /// <param name="ct">Cancels the operation.</param>
    internal async Task<Result> PlaceAsync<T>(Guid id, int place, CancellationToken ct)
        where T : Entity, ITenantOwned, IPlaced
    {
        db.ChangeTracker.Clear();
        var items = await Ordered(db.Set<T>()).ToListAsync(ct);
        var from = items.FindIndex(i => i.Id == id);
        if (from < 0)
        {
            return Result.Failure(StudioErrors.NotFound);
        }

        var moved = items[from];
        items.RemoveAt(from);
        items.Insert(Math.Clamp(place, 0, items.Count), moved);
        for (var i = 0; i < items.Count; i++)
        {
            items[i].PlaceAt(i + 1);
        }

        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <param name="id">What to delete.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <param name="release">Lets go of it whatever refers to it, in the same transaction.</param>
    internal async Task<Result<T>> DeleteAsync<T>(Guid id, CancellationToken ct, Func<Task>? release = null)
        where T : Entity, ITenantOwned, IPlaced
    {
        db.ChangeTracker.Clear();
        if (await db.Set<T>().SingleOrDefaultAsync(i => i.Id == id, ct) is not { } item)
        {
            return Result.Failure<T>(StudioErrors.NotFound);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (release is not null)
        {
            await release();
        }

        await mediaUsage.SetAsync(typeof(T).Name, id, [], ct);
        db.Remove(item);
        audit.Record(new AuditEntry(
            "StudioContent.Deleted", typeof(T).Name, id, new Dictionary<string, string> { ["name"] = item.Label }));
        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success(item);
    }

    private Task<bool> IsSlugTakenAsync<T>(string slug, Guid exceptId, CancellationToken ct)
        where T : Entity, ITenantOwned, IPlaced =>
        db.Set<T>().AnyAsync(i => EF.Property<string>(i, nameof(IPublished.Slug)) == slug && i.Id != exceptId, ct);
}
