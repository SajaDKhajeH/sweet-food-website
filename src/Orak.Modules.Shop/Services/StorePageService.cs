using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>The text pages of the shop, as its staff edits them (SHOP.md §5).</summary>
public sealed class StorePageService(
    OrakDbContext db,
    IPermissionGuard guard,
    IAuditService audit,
    IMediaUsageWriter mediaUsage,
    Redirects redirects,
    ICacheInvalidationPublisher cache)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    /// <returns>Every page, whatever its status, in the order of the site.</returns>
    public async Task<Result<IReadOnlyList<StorePageItem>>> ListAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<StorePageItem>>(denied.Error!);
        }

        return Result.Success<IReadOnlyList<StorePageItem>>(await Ordered(db.Set<StorePage>().AsNoTracking())
            .Select(p => new StorePageItem(p.Id, p.Title, p.Slug, p.Status))
            .ToListAsync(ct));
    }

    public async Task<Result<StorePageInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<StorePageInput>(denied.Error!);
        }

        var input = await db.Set<StorePage>().AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new StorePageInput
            {
                Title = p.Title,
                Slug = p.Slug,
                BodyHtml = p.BodyHtml,
                ShowInFooter = p.ShowInFooter,
                Status = p.Status,
                SeoTitle = p.SeoTitle,
                SeoDescription = p.SeoDescription,
            })
            .SingleOrDefaultAsync(ct);
        return input is null
            ? Result.Failure<StorePageInput>(ShopErrors.PageNotFound)
            : Result.Success(input);
    }

    /// <param name="id">Null for a new page, which goes to the end of the list.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The id of the page.</returns>
    public async Task<Result<Guid>> SaveAsync(Guid? id, StorePageInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var validated = StorePageValidator.Validate(input);
        if (!validated.IsSuccess)
        {
            return Result.Failure<Guid>(validated.Error!);
        }

        var values = validated.Value;

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        StorePage page;
        if (id is null)
        {
            page = new StorePage();
            page.PlaceAt((await db.Set<StorePage>().MaxAsync(p => (int?)p.SortOrder, ct) ?? 0) + 1);
            db.Add(page);
        }
        else if (await db.Set<StorePage>().SingleOrDefaultAsync(p => p.Id == id, ct) is { } existing)
        {
            page = existing;
        }
        else
        {
            return Result.Failure<Guid>(ShopErrors.PageNotFound);
        }

        if (await IsSlugTakenAsync(values.Slug, page.Id, ct))
        {
            return Result.Failure<Guid>(ShopErrors.SlugTaken.For(nameof(input.Slug)));
        }

        var before = id is null ? (object)"-" : page.Status;
        var wasNeeded = OnlineOrdering.IsPage(page);
        if (id is not null && page.Status != PublishStatus.Draft && page.Slug != values.Slug)
        {
            // Visitors and search engines may know it.
            await redirects.AddMoveAsync(ShopPath.Page + page.Slug, ShopPath.Page + values.Slug, ct);
        }

        page.Apply(values);
        if (wasNeeded && !OnlineOrdering.IsPage(page) && await OnlineOrdering.IsEnabledAsync(db, ct))
        {
            return Result.Failure<Guid>(ShopErrors.PageNeeded.For(
                page.Status == PublishStatus.Published ? nameof(input.Slug) : nameof(input.Status)));
        }

        if (!before.Equals(page.Status))
        {
            audit.Record(new AuditEntry(
                "StorePage.StatusChanged",
                nameof(StorePage),
                page.Id,
                new Dictionary<string, string> { ["name"] = page.Title, ["from"] = before.ToString()!, ["to"] = page.Status.ToString() }));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await mediaUsage.SetAsync(nameof(StorePage), page.Id, RichText.ImageIds(page.BodyHtml), ct))
        {
            return Result.Failure<Guid>(ShopErrors.ImageNotFound.For(nameof(input.BodyHtml)));
        }

        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Somebody else may have taken the slug since it was checked.
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            if (await IsSlugTakenAsync(values.Slug, page.Id, ct))
            {
                return Result.Failure<Guid>(ShopErrors.SlugTaken.For(nameof(input.Slug)));
            }

            throw;
        }

        return Result.Success(page.Id);
    }

    /// <summary>Puts it at a place of the list and moves the others.</summary>
    /// <param name="id">What to move.</param>
    /// <param name="place">Counted from 0; the nearest one there is.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> PlaceAsync(Guid id, int place, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        var pages = await Ordered(db.Set<StorePage>()).ToListAsync(ct);
        var from = pages.FindIndex(p => p.Id == id);
        if (from < 0)
        {
            return Result.Failure(ShopErrors.PageNotFound);
        }

        var moved = pages[from];
        pages.RemoveAt(from);
        pages.Insert(Math.Clamp(place, 0, pages.Count), moved);
        for (var i = 0; i < pages.Count; i++)
        {
            pages[i].PlaceAt(i + 1);
        }

        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.DeleteCatalog) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        if (await db.Set<StorePage>().SingleOrDefaultAsync(p => p.Id == id, ct) is not { } page)
        {
            return Result.Failure(ShopErrors.PageNotFound);
        }

        if (OnlineOrdering.IsPage(page) && await OnlineOrdering.IsEnabledAsync(db, ct))
        {
            return Result.Failure(ShopErrors.PageNeeded);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await mediaUsage.SetAsync(nameof(StorePage), id, [], ct);
        db.Remove(page);
        audit.Record(new AuditEntry(
            "StorePage.Deleted", nameof(StorePage), id, new Dictionary<string, string> { ["name"] = page.Title }));
        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private static IOrderedQueryable<StorePage> Ordered(IQueryable<StorePage> pages) =>
        pages.OrderBy(p => p.SortOrder).ThenBy(p => p.Id);

    private Task<bool> IsSlugTakenAsync(string slug, Guid exceptId, CancellationToken ct) =>
        db.Set<StorePage>().AnyAsync(p => p.Slug == slug && p.Id != exceptId, ct);
}
