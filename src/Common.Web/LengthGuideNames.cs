using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;

namespace Orak.Web.Common;

/// <summary>What the guide of lengths knows, as buyers and staff read it.</summary>
internal static class LengthGuideNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, GarmentKind kind) => kind switch
    {
        GarmentKind.Blouse => localizer["Shop.Garment.Blouse"],
        GarmentKind.ShortCoat => localizer["Shop.Garment.ShortCoat"],
        GarmentKind.LongCoat => localizer["Shop.Garment.LongCoat"],
        GarmentKind.Dress => localizer["Shop.Garment.Dress"],
        GarmentKind.StraightSkirt => localizer["Shop.Garment.StraightSkirt"],
        GarmentKind.FlaredSkirt => localizer["Shop.Garment.FlaredSkirt"],
        GarmentKind.Trousers => localizer["Shop.Garment.Trousers"],
        GarmentKind.Jacket => localizer["Shop.Garment.Jacket"],
        GarmentKind.MensShirt => localizer["Shop.Garment.MensShirt"],
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A garment without a name."),
    };

    /// <summary>In the order of <see cref="Modules.Shop.Services.LengthGuideNumbers.SizePercents"/>.</summary>
    public static IReadOnlyList<string> Sizes(IStringLocalizer<SharedResource> localizer) =>
    [
        localizer["Shop.GarmentSize.To40"],
        localizer["Shop.GarmentSize.To44"],
        localizer["Shop.GarmentSize.To48"],
        localizer["Shop.GarmentSize.To52"],
        localizer["Shop.GarmentSize.Above"],
    ];
}
