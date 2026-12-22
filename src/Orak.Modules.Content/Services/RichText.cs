using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Ganss.Xss;

namespace Orak.Modules.Content.Services;

/// <summary>
/// Formatted text written by tenants. Every service that stores some passes it through <see cref="Sanitize"/> first;
/// that is what makes it safe to show unencoded (SECURITY.md §4).
/// </summary>
public static partial class RichText
{
    /// <summary>Of the HTML, tags included. The storing service refuses more with a message of its own.</summary>
    public const int MaxLength = 50_000;

    // Shared: once configured, it may be used by many threads.
    private static readonly HtmlSanitizer Sanitizer = Create();

    /// <returns>The allowed part of the HTML, or null when nothing visible is left.</returns>
    public static string? Sanitize(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(html.Length, MaxLength);
        using var document = Sanitizer.SanitizeDom(html);
        var body = document.Body!;
        return string.IsNullOrWhiteSpace(body.TextContent) && body.QuerySelector("img") is null
            ? null
            : body.InnerHtml.Trim();
    }

    /// <returns>The images of the media library that a sanitized text shows.</returns>
    public static IReadOnlyCollection<Guid> ImageIds(string? sanitizedHtml) => sanitizedHtml is null
        ? []
        : [.. ImageSource().Matches(sanitizedHtml).Select(m => Guid.ParseExact(m.Groups["id"].Value, "N")).Distinct()];

    private static HtmlSanitizer Create()
    {
        var sanitizer = new HtmlSanitizer(new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "p", "br", "strong", "em", "u", "ul", "ol", "li", "h2", "h3", "h4", "a", "blockquote", "img",
                "table", "thead", "tbody", "tr", "th", "td",
            },
            AllowedAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "href", "src", "alt", "width", "height", "colspan", "rowspan",
            },
            AllowedSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "http", "https", "tel", "mailto" },
            UriAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "href", "src" },
        });
        sanitizer.PostProcessNode += (_, args) => Finish(args.Node);
        return sanitizer;
    }

    private static void Finish(INode node)
    {
        switch (node)
        {
            case IHtmlAnchorElement link when IsExternal(link.GetAttribute("href")):
                link.SetAttribute("rel", "nofollow noopener noreferrer");
                link.SetAttribute("target", "_blank");
                break;

            // Only images of the site itself: another host would learn who reads the page.
            case IHtmlImageElement image when !MediaAddress().IsMatch(image.GetAttribute("src") ?? string.Empty):
                image.Remove();
                break;
        }
    }

    private static bool IsExternal(string? address) =>
        address is not null
        && (address.StartsWith("http", StringComparison.OrdinalIgnoreCase) || address.StartsWith("//", StringComparison.Ordinal));

    [GeneratedRegex(@"\A/media/[0-9a-f]{32}/(thumb|md|lg)\z", RegexOptions.CultureInvariant)]
    private static partial Regex MediaAddress();

    // The sanitizer has written the attributes, always in double quotes.
    [GeneratedRegex(@"\ssrc=""/media/(?<id>[0-9a-f]{32})/", RegexOptions.CultureInvariant)]
    private static partial Regex ImageSource();
}
