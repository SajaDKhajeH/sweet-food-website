using System.Collections.Concurrent;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Services;
using Orak.SharedKernel.Results;

namespace Orak.ComponentTests;

/// <summary>A media library in memory.</summary>
internal sealed class FakeMedia : IMediaLibrary, IMediaService
{
    private int _running;

    public List<MediaItem> Items { get; } = [];

    public Dictionary<Guid, MediaUse[]> Uses { get; } = [];

    /// <summary>What the next uploads answer; after that they succeed.</summary>
    public ConcurrentQueue<Error> Refusals { get; } = [];

    public MediaItem Add(string name, string altText = "")
    {
        var item = new MediaItem(Guid.CreateVersion7(), name, altText, 1200, 800, 2048, DateTimeOffset.UnixEpoch, false);
        Items.Insert(0, item);
        return item;
    }

    public Task<Result<MediaPage>> ListAsync(string? search, int page, CancellationToken ct, bool onlyUndescribed = false) => Alone(() =>
    {
        var found = Items.Where(i => !(onlyUndescribed && i.AltText.Length > 0))
            .Where(i => string.IsNullOrEmpty(search) || i.FileName.Contains(search, StringComparison.Ordinal)).ToList();
        return Result.Success(new MediaPage(
            [.. found.Skip((page - 1) * MediaLibraryLimits.PageSize).Take(MediaLibraryLimits.PageSize)], found.Count));
    });

    public Task<Result<MediaStorageUse>> GetStorageUseAsync(CancellationToken ct) =>
        Alone(() => Result.Success(new MediaStorageUse(Items.Count, Items.Sum(i => i.SizeBytes))));

    public Task<Result<IReadOnlyList<MediaUse>>> GetUsesAsync(Guid id, CancellationToken ct) =>
        Alone(() => Result.Success<IReadOnlyList<MediaUse>>(Uses.GetValueOrDefault(id, [])));

    public Task<Result<string>> DescribeAsync(Guid id, string? altText, CancellationToken ct) => Alone(() =>
    {
        var index = Items.FindIndex(i => i.Id == id);
        Items[index] = Items[index] with { AltText = altText ?? string.Empty };
        return Result.Success(Items[index].AltText);
    });

    public Task<Result> DeleteAsync(Guid id, CancellationToken ct) => Alone(() =>
    {
        Items.RemoveAll(i => i.Id == id);
        return Result.Success();
    });

    public async Task<Result<Guid>> UploadAsync(string fileName, Stream content, CancellationToken ct)
    {
        await content.CopyToAsync(Stream.Null, ct);
        return await Alone(() => Refusals.TryDequeue(out var refusal)
            ? Result.Failure<Guid>(refusal)
            : Result.Success(Add(fileName).Id));
    }

    // As strict as the database context, which does one thing at a time.
    private async Task<T> Alone<T>(Func<T> action)
    {
        Interlocked.Increment(ref _running).ShouldBe(1, "two operations at once");
        await Task.Delay(5);
        var result = action();
        Interlocked.Decrement(ref _running);
        return result;
    }
}
