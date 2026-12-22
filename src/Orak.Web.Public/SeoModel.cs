using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;

namespace Orak.Web.Public;

/// <summary>What a page tells the layout for the head of the document (SEO-PWA.md §1.1).</summary>
/// <param name="Title">Without the name of the site; null for the home page, which is the site itself.</param>
/// <param name="Description">For search results; null when the page has nothing of its own to say.</param>
/// <param name="Path">
/// The encoded address that search engines should keep, where it is not simply that of the request without its query.
/// </param>
/// <param name="Image">For previews in messengers; the logo when null.</param>
/// <param name="NoIndex">Keeps the page out of search results; it then has no address to keep either.</param>
internal sealed record SeoModel(
    string? Title, string? Description = null, string? Path = null, MediaImage? Image = null, bool NoIndex = false)
{
    /// <summary>For search engines, made by <see cref="StructuredData"/>.</summary>
    public IReadOnlyList<JsonObject> Data { get; init; } = [];

    public static SeoModel From(ViewDataDictionary viewData) => viewData[nameof(SeoModel)] as SeoModel ?? new(Title: null);

    public void AddTo(ViewDataDictionary viewData) => viewData[nameof(SeoModel)] = this;

    /// <summary>For the browser tab and search results.</summary>
    public string FullTitle(SiteProfile site) =>
        Title is null ? site.DefaultSeoTitle ?? site.BusinessName : $"{Title} | {site.BusinessName}";

    /// <summary>The default belongs to the home page only: the same text on every page says nothing about any.</summary>
    public string? DescriptionFor(SiteProfile site) => Description ?? (Title is null ? site.DefaultSeoDescription : null);
}
