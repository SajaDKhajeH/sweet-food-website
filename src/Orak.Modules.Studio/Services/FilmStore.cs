using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Studio.Domain;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Services;

/// <summary>
/// The film files of the current tenant, in <c>{Storage:Root}/{TenantId}/films</c>. No caller names a folder or a file:
/// both are ids. Performs no authorization.
/// </summary>
public sealed class FilmStore(
    ITenantContext tenantContext,
    IOptions<StorageOptions> storage,
    IOptions<StudioOptions> options,
    TimeProvider clock,
    ILogger<FilmStore> logger)
{
    private const long Megabyte = 1024 * 1024;

    /// <summary>So much is written between two looks at the disk.</summary>
    private const long DiskCheckBytes = 16 * Megabyte;

    private const string Extension = ".mp4";
    private const string PartialExtension = ".partial";

    /// <summary>The largest file that is taken.</summary>
    public long MaxBytes => options.Value.MaxFilmMegabytes * Megabyte;

    /// <summary>Films are counted and added one at a time. Only the CMS writes them, and it is one process.</summary>
    private static readonly Lock Adding = new();

    private long MaxStorageBytes => options.Value.MaxFilmStorageGigabytes * 1024 * Megabyte;

    private string Folder => Path.Combine(
        storage.Value.Root,
        (tenantContext.TenantId ?? throw new TenantIsolationException("Films cannot be reached without a tenant.")).ToString("D"),
        "films");

    /// <summary>Keeps a film that every browser plays, and nothing else.</summary>
    internal async Task<Result<FilmFile>> SaveAsync(Stream content, CancellationToken ct)
    {
        Directory.CreateDirectory(Folder);

        // Soon enough to stop a file that cannot fit; what counts is asked again at the end.
        var spaceLeft = MaxStorageBytes - new DirectoryInfo(Folder).EnumerateFiles().Sum(f => f.Length);
        var id = Guid.CreateVersion7();
        var partial = PathOf(id) + PartialExtension;
        try
        {
            Mp4Info? info;
            long bytes = 0, nextDiskCheck = 0;
            await using (var file = new FileStream(
                partial, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous))
            {
                var chunk = new byte[81920];
                int read;
                while ((read = await content.ReadAsync(chunk, ct)) > 0)
                {
                    bytes += read;
                    if (bytes > MaxBytes || bytes > spaceLeft)
                    {
                        return Result.Failure<FilmFile>(bytes > MaxBytes ? StudioErrors.FilmTooLarge : StudioErrors.FilmSpaceFull);
                    }

                    if (bytes >= nextDiskCheck)
                    {
                        if (IsDiskFull())
                        {
                            return Result.Failure<FilmFile>(StudioErrors.FilmSpaceFull);
                        }

                        nextDiskCheck = bytes + DiskCheckBytes;
                    }

                    await file.WriteAsync(chunk.AsMemory(0, read), ct);
                }

                await file.FlushAsync(ct);
                info = Mp4Info.Read(file);
            }

            if (info is not { IsPlayable: true })
            {
                return Result.Failure<FilmFile>(info is null ? StudioErrors.FilmNotMp4 : StudioErrors.FilmCodec);
            }

            lock (Adding)
            {
                if (new DirectoryInfo(Folder).EnumerateFiles("*" + Extension).Sum(f => f.Length) + bytes > MaxStorageBytes)
                {
                    return Result.Failure<FilmFile>(StudioErrors.FilmSpaceFull);
                }

                File.Move(partial, PathOf(id));
            }

            return Result.Success(new FilmFile(id, bytes, info.DurationSeconds));
        }
        finally
        {
            File.Delete(partial);
        }
    }

    /// <returns>Null when there is no such film of this tenant.</returns>
    internal FilmFile? Find(Guid id)
    {
        using var file = OpenRead(id);
        return file is null ? null : new FilmFile(id, file.Length, Mp4Info.Read(file)?.DurationSeconds);
    }

    /// <summary>For the caller to dispose; null when there is none.</summary>
    internal Stream? OpenRead(Guid id)
    {
        try
        {
            return new FileStream(
                PathOf(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, FileOptions.Asynchronous);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Deletes what nothing uses, unless it is so new that somebody may be about to save it.</summary>
    /// <returns>How many files.</returns>
    internal int DeleteUnused(IReadOnlySet<Guid> used, TimeSpan keepFor)
    {
        var folder = new DirectoryInfo(Folder);
        if (!folder.Exists)
        {
            return 0;
        }

        var limit = clock.GetUtcNow().UtcDateTime - keepFor;
        var unused = folder.EnumerateFiles()
            .Where(f => f.LastWriteTimeUtc < limit
                && !(Guid.TryParseExact(Path.GetFileNameWithoutExtension(f.Name), "N", out var id) && used.Contains(id)))
            .ToList();
        return unused.Count(TryDelete);
    }

    /// <summary>One that somebody is just watching or scanning waits for the next time, and does not keep the others.</summary>
    private bool TryDelete(FileInfo file)
    {
        try
        {
            file.Delete();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(e, "The unused film file {File} cannot be deleted now", file.Name);
            return false;
        }
    }

    private bool IsDiskFull()
    {
        long free;
        try
        {
            free = new DriveInfo(Path.GetFullPath(Folder)).AvailableFreeSpace;
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            // A network share, or a disk that does not say it.
            return false;
        }

        if (free >= options.Value.MinFreeDiskGigabytes * 1024 * Megabyte)
        {
            return false;
        }

        logger.LogError("A film was refused: only {FreeMegabytes} MB are free on the disk", free / Megabyte);
        return true;
    }

    private string PathOf(Guid id) => Path.Combine(Folder, id.ToString("N") + Extension);
}
