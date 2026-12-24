using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;

namespace Orak.Web.Common;

/// <summary>What people read for a colour, a size and the goods that come in them.</summary>
internal static class GoodsNames
{
    /// <summary>A size alone, as on a button.</summary>
    public static string Size(IStringLocalizer<SharedResource> localizer, string size) =>
        size == SizeNames.MadeToMeasure ? localizer["Shop.Size.MadeToMeasure"]

        // 2XL is written with the digit of its letters.
        : size.Any(char.IsAsciiLetter) ? size
        : FaDigits.ToPersian(size);

    /// <summary>A size in a sentence: a number or a letter does not say by itself what it is.</summary>
    public static string SizeInText(IStringLocalizer<SharedResource> localizer, string size) =>
        char.IsAsciiLetterOrDigit(size[0]) ? localizer["Shop.Size.Named", Size(localizer, size)] : Size(localizer, size);

    /// <returns>Empty for what has neither.</returns>
    public static string Variant(IStringLocalizer<SharedResource> localizer, string? color, string? size) =>
        (color, size) switch
        {
            (null, null) => string.Empty,
            (_, null) => FaDigits.ToPersian(color),
            (null, _) => SizeInText(localizer, size),
            _ => localizer["Shop.Size.WithColor", FaDigits.ToPersian(color), SizeInText(localizer, size)],
        };

    /// <summary>The product with its colour and size.</summary>
    public static string Full(IStringLocalizer<SharedResource> localizer, string product, string? color, string? size) =>
        $"{FaDigits.ToPersian(product)} {Variant(localizer, color, size)}".TrimEnd();
}
