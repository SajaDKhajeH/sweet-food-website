using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Services;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>How the families of colours are called and drawn.</summary>
internal static class ColorFamilyNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, ColorFamily family) => family switch
    {
        ColorFamily.White => localizer["Public.Color.White"],
        ColorFamily.Black => localizer["Public.Color.Black"],
        ColorFamily.Grey => localizer["Public.Color.Grey"],
        ColorFamily.Beige => localizer["Public.Color.Beige"],
        ColorFamily.Brown => localizer["Public.Color.Brown"],
        ColorFamily.Red => localizer["Public.Color.Red"],
        ColorFamily.Pink => localizer["Public.Color.Pink"],
        ColorFamily.Orange => localizer["Public.Color.Orange"],
        ColorFamily.Yellow => localizer["Public.Color.Yellow"],
        ColorFamily.Green => localizer["Public.Color.Green"],
        ColorFamily.Blue => localizer["Public.Color.Blue"],
        ColorFamily.Purple => localizer["Public.Color.Purple"],
        _ => throw new ArgumentOutOfRangeException(nameof(family)),
    };

    public static string Hex(ColorFamily family) => family switch
    {
        ColorFamily.White => "#ffffff",
        ColorFamily.Black => "#1c1c1f",
        ColorFamily.Grey => "#8c8d92",
        ColorFamily.Beige => "#e0d2b8",
        ColorFamily.Brown => "#80573a",
        ColorFamily.Red => "#b3202c",
        ColorFamily.Pink => "#e6a9b8",
        ColorFamily.Orange => "#e07b28",
        ColorFamily.Yellow => "#e3b632",
        ColorFamily.Green => "#3f7a4f",
        ColorFamily.Blue => "#2f5fa5",
        ColorFamily.Purple => "#6f4596",
        _ => throw new ArgumentOutOfRangeException(nameof(family)),
    };

    /// <summary>In the address of a list.</summary>
    public static string Key(ColorFamily family) => family.ToString().ToLowerInvariant();

    /// <returns>The name of a colour a list was asked for: of a family, or the name itself.</returns>
    public static string Named(IStringLocalizer<SharedResource> localizer, string asked) =>
        Enum.GetValues<ColorFamily>().Where(f => Key(f) == asked).Select(f => For(localizer, f)).FirstOrDefault() ?? asked;
}
