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

/// <summary>The categories of the shop, as its staff edits them (SHOP.md §5).</summary>
public sealed class ShopCategoryService(
    OrakDbContext db,
    IPermissionGuard guard,
    IAuditService audit,
    IMediaReader media,
    IMediaUsageWriter mediaUsage,
    Redirects redirects,
    ICacheInvalidationPublisher cache)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    /// <returns>Every category, whatever its status, in the order of the site.</returns>
    public async Task<Result<IReadOnlyList<ShopCategoryItem>>> ListAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<ShopCategoryItem>>(denied.Error!);
        }

        return Result.Success<IReadOnlyList<ShopCategoryItem>>(await Ordered(db.Set<ShopCategory>().AsNoTracking())
            .Select(c => new ShopCategoryItem(c.Id, c.Name, c.Slug, c.Status, c.ImageMediaId))
            .ToListAsync(ct));
    }

    public async Task<Result<ShopCategoryInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<ShopCategoryInput>(denied.Error!);
        }

        var input = await db.Set<ShopCategory>().AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new ShopCategoryInput
            {
                Name = c.Name,
                Slug = c.Slug,
                DescriptionHtml = c.DescriptionHtml,
                ImageMediaId = c.ImageMediaId,
                Status = c.Status,
                SeoTitle = c.SeoTitle,
                SeoDescription = c.SeoDescription,
            })
            .SingleOrDefaultAsync(ct);
        return input is null
            ? Result.Failure<ShopCategoryInput>(ShopErrors.CategoryNotFound)
            : Result.Success(input);
    }

    /// <param name="id">Null for a new category, which goes to the end of the list.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The id of the category.</returns>
    public async Task<Result<Guid>> SaveAsync(Guid? id, ShopCategoryInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var validated = ShopCategoryValidator.Validate(input);
        if (!validated.IsSuccess)
        {
            return Result.Failure<Guid>(validated.Error!);
        }

        var values = validated.Value;
        if (values.ImageMediaId is { } image && (await media.FindAsync([image], ct)).Count == 0)
        {
            return Result.Failure<Guid>(ShopErrors.ImageNotFound.For(nameof(input.ImageMediaId)));
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        ShopCategory category;
        if (id is null)
        {
            category = new ShopCategory();
            category.PlaceAt((await db.Set<ShopCategory>().MaxAsync(c => (int?)c.SortOrder, ct) ?? 0) + 1);
            db.Add(category);
        }
        else if (await db.Set<ShopCategory>().SingleOrDefaultAsync(c => c.Id == id, ct) is { } existing)
        {
            category = existing;
        }
        else
        {
            return Result.Failure<Guid>(ShopErrors.CategoryNotFound);
        }

        if (await IsSlugTakenAsync(values.Slug, category.Id, ct))
        {
            return Result.Failure<Guid>(ShopErrors.SlugTaken.For(nameof(input.Slug)));
        }

        var before = id is null ? (object)"-" : category.Status;
        if (id is not null && category.Status != PublishStatus.Draft && category.Slug != values.Slug)
        {
            // Visitors and search engines may know it.
            await redirects.AddMoveAsync(ShopPath.Category + category.Slug, ShopPath.Category + values.Slug, ct);
        }

        category.Apply(values);
        if (!before.Equals(category.Status))
        {
            audit.Record(new AuditEntry(
                "ShopCategory.StatusChanged",
                nameof(ShopCategory),
                category.Id,
                new Dictionary<string, string> { ["name"] = category.Name, ["from"] = before.ToString()!, ["to"] = category.Status.ToString() }));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var images = RichText.ImageIds(category.DescriptionHtml);
        if (!await mediaUsage.SetAsync(
            nameof(ShopCategory), category.Id, category.ImageMediaId is { } shown ? [shown, .. images] : images, ct))
        {
            // The image of the category was there a moment ago, so it is most likely one in the text.
            return Result.Failure<Guid>(ShopErrors.ImageNotFound.For(nameof(input.DescriptionHtml)));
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
            if (await IsSlugTakenAsync(values.Slug, category.Id, ct))
            {
                return Result.Failure<Guid>(ShopErrors.SlugTaken.For(nameof(input.Slug)));
            }

            throw;
        }

        return Result.Success(category.Id);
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
        var categories = await Ordered(db.Set<ShopCategory>()).ToListAsync(ct);
        var from = categories.FindIndex(c => c.Id == id);
        if (from < 0)
        {
            return Result.Failure(ShopErrors.CategoryNotFound);
        }

        var moved = categories[from];
        categories.RemoveAt(from);
        categories.Insert(Math.Clamp(place, 0, categories.Count), moved);
        for (var i = 0; i < categories.Count; i++)
        {
            categories[i].PlaceAt(i + 1);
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
        if (await db.Set<ShopCategory>().SingleOrDefaultAsync(c => c.Id == id, ct) is not { } category)
        {
            return Result.Failure(ShopErrors.CategoryNotFound);
        }

        if (await HasProductsAsync(id, ct))
        {
            return Result.Failure(ShopErrors.CategoryHasProducts);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await mediaUsage.SetAsync(nameof(ShopCategory), id, [], ct);
        db.Remove(category);
        audit.Record(new AuditEntry(
            "ShopCategory.Deleted", nameof(ShopCategory), id, new Dictionary<string, string> { ["name"] = category.Name }));
        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Somebody else may have added a product since that was checked.
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            if (await HasProductsAsync(id, ct))
            {
                return Result.Failure(ShopErrors.CategoryHasProducts);
            }

            throw;
        }

        return Result.Success();
    }

    private static IOrderedQueryable<ShopCategory> Ordered(IQueryable<ShopCategory> categories) =>
        categories.OrderBy(c => c.SortOrder).ThenBy(c => c.Id);

    private Task<bool> HasProductsAsync(Guid id, CancellationToken ct) =>
        db.Set<ShopProduct>().AnyAsync(p => p.CategoryId == id, ct);

    private Task<bool> IsSlugTakenAsync(string slug, Guid exceptId, CancellationToken ct) =>
        db.Set<ShopCategory>().AnyAsync(c => c.Slug == slug && c.Id != exceptId, ct);
}
