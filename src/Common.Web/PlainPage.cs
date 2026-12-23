using System.Text.Encodings.Web;

namespace Orak.Web.Common;

/// <summary>What <see cref="PlainPage"/> shows. Only the paragraphs are markup, already encoded.</summary>
/// <param name="Title">Of the page, and its heading.</param>
/// <param name="Plate">The few words on the plate above the heading.</param>
/// <param name="PlateStyle">How the plate looks: a class of error-page.css, or null.</param>
/// <param name="Paragraphs">Already encoded markup.</param>
internal sealed record PlainPageContent(string Title, string Plate, string? PlateStyle, IEnumerable<string> Paragraphs)
{
    public const string Number = "plate--number";
    public const string Loose = "plate--loose";

    /// <summary>Where the visitor can go on, and what the button says. An empty address opens the same page again.</summary>
    public IEnumerable<(string Address, string Text)> Links { get; init; } = [];

    /// <summary>Addresses besides the common ones, which need no encoding.</summary>
    public IEnumerable<string> Stylesheets { get; init; } = [];
}

/// <summary>A page that belongs to no tenant and needs neither the view engine nor the database.</summary>
internal static class PlainPage
{
    public static Task WriteAsync(HttpResponse response, HtmlEncoder encoder, PlainPageContent page, CancellationToken ct)
    {
        var title = encoder.Encode(page.Title);
        var stylesheets = string.Concat(page.Stylesheets.Prepend("/css/error-page.css").Prepend("/css/site.css")
            .Select(s => $"<link rel=\"stylesheet\" href=\"{s}\">"));
        var plateClass = page.PlateStyle is null ? "plate" : $"plate {page.PlateStyle}";
        var paragraphs = string.Concat(page.Paragraphs.Select(p => $"<p>{p}</p>"));
        var links = string.Concat(page.Links.Select(
            (l, i) => $"<a class=\"{(i == 0 ? "button" : "button button--quiet")}\" href=\"{encoder.Encode(l.Address)}\">{encoder.Encode(l.Text)}</a>"));
        var actions = links.Length == 0 ? null : $"<div class=\"error-page__actions\">{links}</div>";

        response.ContentType = "text/html; charset=utf-8";
        response.Headers.CacheControl = "no-store";
        return response.WriteAsync(
            $"""
            <!DOCTYPE html>
            <html lang="fa" dir="rtl">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{title}</title>{stylesheets}</head>
            <body class="error-body"><main class="error-page"><div class="{plateClass}" aria-hidden="true">{encoder.Encode(page.Plate)}</div><h1>{title}</h1>{paragraphs}{actions}</main></body>
            </html>
            """,
            ct);
    }
}
