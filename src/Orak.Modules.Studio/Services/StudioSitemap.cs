namespace Orak.Modules.Studio.Services;

/// <summary>What of a studio search engines should know about.</summary>
public sealed record StudioSitemap(IReadOnlyList<StudioSitemapEntry> Offerings, IReadOnlyList<StudioSitemapEntry> Works, bool HasAbout);

/// <param name="Slug">Its address.</param>
/// <param name="ChangedAt">When it was last saved.</param>
public sealed record StudioSitemapEntry(string Slug, DateTimeOffset ChangedAt);
