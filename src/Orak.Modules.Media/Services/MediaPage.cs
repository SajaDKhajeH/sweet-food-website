namespace Orak.Modules.Media.Services;

/// <param name="Items">The images of the page, the newest first.</param>
/// <param name="TotalCount">On all pages.</param>
public sealed record MediaPage(IReadOnlyList<MediaItem> Items, int TotalCount);
