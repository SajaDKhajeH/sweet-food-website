using Orak.Modules.Media.Services;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>An image of the media module in a page.</summary>
/// <param name="Image">The image.</param>
/// <param name="FallbackAlt">Used when nobody described the image; empty where a text beside it says the same.</param>
/// <param name="Sizes">The <c>sizes</c> attribute: how wide the page shows it.</param>
/// <param name="IsFirst">Visible without scrolling, so loaded at once.</param>
/// <param name="Place">What a phone gets.</param>
internal sealed record ImageModel(
    MediaImage Image, string FallbackAlt, string Sizes, bool IsFirst = false, ImagePlace Place = ImagePlace.Other)
{
    /// <summary>In a grid of two on a phone and four on a computer.</summary>
    public const string CardSizes = "(min-width: 48rem) 16rem, calc(50vw - 1.5rem)";

    // The widths of the media module. A smaller original is not enlarged.
    private static readonly (string Name, int Width)[] Widths = [("thumb", 320), ("md", 800), ("lg", 1600)];

    public string Alt => Image.AltText.Length > 0 ? Image.AltText : FallbackAlt;

    public string Source => MediaEndpoint.AddressOf(Image.Id, "md");

    /// <summary>
    /// The many pixels of a phone would make the browser take one size more than anybody can see there, with twice the
    /// bytes or more. Null where the browser chooses among all.
    /// </summary>
    public (string Media, string Source)? OnPhone => Place switch
    {
        ImagePlace.Card => ("(max-width: 30rem)", MediaEndpoint.AddressOf(Image.Id, "thumb")),
        ImagePlace.Wide => ("(max-width: 47.99rem)", Source),
        _ => null,
    };

    public string SourceSet => string.Join(", ", Widths
        .Select(w => (w.Name, Width: Math.Min(w.Width, Image.Width)))
        .DistinctBy(w => w.Width)
        .Select(w => FormattableString.Invariant($"{MediaEndpoint.AddressOf(Image.Id, w.Name)} {w.Width}w")));
}
