using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Orak.Web.Public;

/// <summary>What a page tells the layout for the head of the document. The other fields come with F-SEO-01.</summary>
/// <param name="Title">Without the name of the site; null for a page that is the site itself.</param>
/// <param name="Description">For search results; null when there is nothing of its own to say.</param>
internal sealed record SeoModel(string? Title, string? Description = null)
{
    public static SeoModel From(ViewDataDictionary viewData) => viewData[nameof(SeoModel)] as SeoModel ?? new(Title: null);

    public void AddTo(ViewDataDictionary viewData) => viewData[nameof(SeoModel)] = this;
}
