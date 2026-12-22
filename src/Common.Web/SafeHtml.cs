using Microsoft.AspNetCore.Html;

namespace Orak.Web.Common;

/// <summary>The only place where stored markup is written without encoding (SECURITY.md §4).</summary>
internal static class SafeHtml
{
    /// <param name="sanitized">Rich text that went through <c>RichText.Sanitize</c> when it was stored; nothing else.</param>
    public static IHtmlContent From(string? sanitized) => new HtmlString(sanitized);
}
