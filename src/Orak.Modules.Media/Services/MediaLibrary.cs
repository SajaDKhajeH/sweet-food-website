using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Media.Services;

internal sealed class MediaLibrary(
    OrakDbContext db,
    IPermissionGuard guard,
    ICurrentUser currentUser,
    IAuditService audit,
    ICacheInvalidationPublisher cache,
    IEnumerable<IMediaOwnerNames> ownerNames,
    TimeProvider clock) : IMediaLibrary
{
    private IQueryable<MediaAsset> Shown =>
        db.Set<MediaAsset>().Where(a => a.Status == MediaStatus.Ready && !a.IsDeleted && !a.IsPrivate);

    public async Task<Result<MediaPage>> ListAsync(
        string? search, int page, CancellationToken ct, bool onlyUndescribed = false)
    {
        if (guard.Require(Permission.EditMedia) is { IsSuccess: false } denied)
        {
            return Result.Failure<MediaPage>(denied.Error!);
        }

        var assets = Shown.AsNoTracking();
        var normalized = PersianText.Normalize(search);
        if (normalized.Length > 0)
        {
            // A file name is kept as it came, so it may hold the Arabic letters that the search was typed with.
            var typed = search!.Trim();
            assets = assets.Where(a => a.AltText.Contains(normalized)
                || a.OriginalFileName.Contains(normalized) || a.OriginalFileName.Contains(typed));
        }

        if (onlyUndescribed)
        {
            assets = assets.Where(a => a.AltText == string.Empty);
        }

        var total = await assets.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * MediaLibraryLimits.PageSize;
        if (skip >= total)
        {
            return Result.Success(new MediaPage([], total));
        }

        var items = await assets
            .OrderByDescending(a => a.CreatedAt).ThenBy(a => a.Id)
            .Skip((int)skip).Take(MediaLibraryLimits.PageSize)
            .Select(a => new MediaItem(
                a.Id,
                a.OriginalFileName,
                a.AltText,
                a.Width,
                a.Height,
                a.SizeBytes,
                a.CreatedAt,
                db.Set<MediaUsage>().Any(u => u.MediaAssetId == a.Id)))
            .ToListAsync(ct);
        return Result.Success(new MediaPage(items, total));
    }

    public async Task<Result<MediaStorageUse>> GetStorageUseAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditMedia) is { IsSuccess: false } denied)
        {
            return Result.Failure<MediaStorageUse>(denied.Error!);
        }

        return Result.Success(await Shown
            .GroupBy(_ => 1)
            .Select(g => new MediaStorageUse(g.Count(), g.Sum(a => a.SizeBytes)))
            .SingleOrDefaultAsync(ct) ?? new MediaStorageUse(0, 0));
    }

    public async Task<Result<IReadOnlyList<MediaUse>>> GetUsesAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditMedia) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<MediaUse>>(denied.Error!);
        }

        var usages = await db.Set<MediaUsage>().AsNoTracking()
            .Where(u => u.MediaAssetId == id)
            .OrderBy(u => u.OwnerType).ThenBy(u => u.CreatedAt).ThenBy(u => u.Id)
            .Select(u => new { u.OwnerType, u.OwnerId })
            .ToListAsync(ct);

        var uses = new List<MediaUse>(usages.Count);
        foreach (var owners in usages.GroupBy(u => u.OwnerType, u => u.OwnerId))
        {
            var names = new Dictionary<Guid, string>();
            foreach (var source in ownerNames)
            {
                foreach (var (owner, name) in await source.FindAsync(owners.Key, [.. owners], ct))
                {
                    names[owner] = name;
                }
            }

            uses.AddRange(owners.Select(owner => new MediaUse(owners.Key, owner, names.GetValueOrDefault(owner))));
        }

        return Result.Success<IReadOnlyList<MediaUse>>(uses);
    }

    public async Task<Result<string>> DescribeAsync(Guid id, string? altText, CancellationToken ct)
    {
        if (guard.Require(Permission.EditMedia) is { IsSuccess: false } denied)
        {
            return Result.Failure<string>(denied.Error!);
        }

        var text = PersianText.Normalize(altText);
        if (text.Length > MediaLibraryLimits.AltTextMaxLength)
        {
            return Result.Failure<string>(MediaErrors.AltTextTooLong);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        if (await Shown.SingleOrDefaultAsync(a => a.Id == id, ct) is not { } asset)
        {
            return Result.Failure<string>(MediaErrors.NotFound);
        }

        asset.Describe(text);
        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        return Result.Success(text);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditMedia) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        var now = clock.GetUtcNow();
        var user = currentUser.UserId;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // First the image, then the question who uses it: whoever is about to use it (MediaUsageWriter) has locked the
        // same row, so one of the two sees what the other did. Leaving without a commit takes the deletion back.
        var deleted = await Shown.Where(a => a.Id == id).ExecuteUpdateAsync(
            s => s
                .SetProperty(a => a.IsDeleted, true)
                .SetProperty(a => a.UpdatedAt, now)
                .SetProperty(a => a.UpdatedBy, user),
            ct);
        if (deleted == 0)
        {
            return Result.Failure(MediaErrors.NotFound);
        }

        if (await db.Set<MediaUsage>().AnyAsync(u => u.MediaAssetId == id, ct))
        {
            return Result.Failure(MediaErrors.InUse);
        }

        audit.Record(new AuditEntry("MediaAsset.Deleted", nameof(MediaAsset), id));
        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }
}
