using Orak.SharedKernel.Results;

namespace Orak.Modules.Media.Services;

/// <summary>The images of the current tenant, as its staff looks after them (CMS-UX.md §3.5).</summary>
public interface IMediaLibrary
{
    /// <param name="search">Part of the file name or the description; everything when empty.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <param name="onlyUndescribed">Those that nobody described yet.</param>
    Task<Result<MediaPage>> ListAsync(string? search, int page, CancellationToken ct, bool onlyUndescribed = false);

    Task<Result<MediaStorageUse>> GetStorageUseAsync(CancellationToken ct);

    /// <returns>What shows the image; an image nobody knows has no uses.</returns>
    Task<Result<IReadOnlyList<MediaUse>>> GetUsesAsync(Guid id, CancellationToken ct);

    /// <returns>The description as stored.</returns>
    Task<Result<string>> DescribeAsync(Guid id, string? altText, CancellationToken ct);

    /// <summary>
    /// Takes an image that nothing shows out of the library. Its files stay for 30 days (<see cref="MediaCleanup"/>).
    /// </summary>
    Task<Result> DeleteAsync(Guid id, CancellationToken ct);
}
