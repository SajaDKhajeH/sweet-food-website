using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Html;
using Orak.Modules.Content.Services;

namespace Orak.Web.Common;

/// <summary>The only place where markup is written without the encoding of Razor (SECURITY.md §4).</summary>
internal static class SafeHtml
{
    // Escapes < > & and quotes inside values, so that no text can end the script element. Persian stays readable.
    private static readonly JsonSerializerOptions Script = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Arabic),
    };

    /// <summary>A block of data for search engines. Browsers never run it, so the CSP does not concern it.</summary>
    public static IHtmlContent JsonLd(JsonObject data) =>
        new HtmlString($"<script type=\"application/ld+json\">{data.ToJsonString(Script)}</script>");

    /// <param name="sanitized">Rich text that went through <c>RichText.Sanitize</c> when it was stored; nothing else.</param>
    public static IHtmlContent From(string? sanitized) => new HtmlString(sanitized);

    /// <summary>The logo of a network, which is a constant of the code.</summary>
    public static IHtmlContent Logo(SocialNetwork network) => new HtmlString(SocialNetworkLogos.For(network));

    /// <summary>The same for a component of Blazor.</summary>
    public static MarkupString LogoMarkup(SocialNetwork network) => new(SocialNetworkLogos.For(network));
}
