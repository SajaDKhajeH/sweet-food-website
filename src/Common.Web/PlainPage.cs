using System.Text.Encodings.Web;

namespace Orak.Web.Common;

/// <summary>A page that belongs to no tenant and needs neither the view engine nor the database.</summary>
internal static class PlainPage
{
    /// <param name="response">Gets the page.</param>
    /// <param name="encoder">Encodes the title.</param>
    /// <param name="title">Of the page, and its heading.</param>
    /// <param name="paragraphs">Already encoded markup.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <param name="stylesheets">Addresses besides the common one, which need no encoding.</param>
    public static Task WriteAsync(
        HttpResponse response,
        HtmlEncoder encoder,
        string title,
        IEnumerable<string> paragraphs,
        CancellationToken ct,
        params IEnumerable<string> stylesheets)
    {
        var encodedTitle = encoder.Encode(title);
        var links = string.Concat(stylesheets.Prepend("/css/site.css").Select(s => $"<link rel=\"stylesheet\" href=\"{s}\">"));

        response.ContentType = "text/html; charset=utf-8";
        response.Headers.CacheControl = "no-store";
        return response.WriteAsync(
            $"""
            <!DOCTYPE html>
            <html lang="fa" dir="rtl">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{encodedTitle}</title>{links}</head>
            <body><main class="container"><h1>{encodedTitle}</h1>{string.Concat(paragraphs.Select(p => $"<p>{p}</p>"))}</main></body>
            </html>
            """,
            ct);
    }
}
