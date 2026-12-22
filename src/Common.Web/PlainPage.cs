using System.Text.Encodings.Web;

namespace Orak.Web.Common;

/// <summary>A page that belongs to no tenant and needs neither the view engine nor the database.</summary>
internal static class PlainPage
{
    /// <param name="paragraphs">Already encoded markup.</param>
    public static Task WriteAsync(
        HttpResponse response,
        HtmlEncoder encoder,
        string title,
        IEnumerable<string> paragraphs,
        CancellationToken ct)
    {
        var encodedTitle = encoder.Encode(title);

        response.ContentType = "text/html; charset=utf-8";
        response.Headers.CacheControl = "no-store";
        return response.WriteAsync(
            $"""
            <!DOCTYPE html>
            <html lang="fa" dir="rtl">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{encodedTitle}</title><link rel="stylesheet" href="/css/site.css"></head>
            <body><main class="container"><h1>{encodedTitle}</h1>{string.Concat(paragraphs.Select(p => $"<p>{p}</p>"))}</main></body>
            </html>
            """,
            ct);
    }
}
