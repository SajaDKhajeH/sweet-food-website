using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>What the guide of lengths asks on the page of one product (METRE-PICKER.md §5).</summary>
/// <param name="Product">The fabric.</param>
/// <param name="Color">The chosen one.</param>
/// <param name="Numbers">Of the shop.</param>
/// <param name="Topics">What the fabric is for, at least one.</param>
/// <param name="Garments">Those that are shown, the ones the fabric is for first.</param>
/// <param name="CanAsk">Whether the page has a section with the ways to reach the shop.</param>
internal sealed record LengthGuideModel(
    ShopProductDetails Product,
    ShopProductColor Color,
    LengthGuideNumbers Numbers,
    IReadOnlyList<LengthGuideTopic> Topics,
    IReadOnlyList<GarmentLength> Garments,
    bool CanAsk)
{
    /// <summary>Of the button that opens it.</summary>
    public const string Id = "length-guide";

    /// <summary>What most fabrics have, for one whose width the staff did not enter.</summary>
    public const int UsualWidthCm = 150;

    /// <returns>Null when there is nothing to ask.</returns>
    public static LengthGuideModel? For(
        IStringLocalizer<SharedResource> localizer, ShopProductDetails product, ShopProductColor color, LengthGuideNumbers numbers, bool canAsk)
    {
        int Count(string words) => FabricPurpose.Count(product.UsageText, words);

        // Of "men's shirt" the noun has to be there; the other words only decide between two shirts.
        int Fit(GarmentKind kind)
        {
            var name = LengthGuideNames.For(localizer, kind);
            return Count(name.Split(' ')[0]) == 0 ? 0 : Count(name);
        }

        var garments = numbers.Garments.Where(g => g.IsShown).OrderByDescending(g => Fit(g.Kind)).ToList();
        LengthGuideTopic[] possible = garments.Count > 0 ? Enum.GetValues<LengthGuideTopic>() : [LengthGuideTopic.Curtain, LengthGuideTopic.Tablecloth];
        var said = possible.Where(topic => Count(topic switch
        {
            LengthGuideTopic.Garment => localizer["Public.Guide.GarmentWords"],
            LengthGuideTopic.Curtain => localizer["Public.Guide.CurtainWords"],
            _ => localizer["Public.Guide.TableclothWords"],
        }) > 0).ToArray();

        // Clothes only, but the shop offers none of them: a curtain is no answer.
        var isOnlyClothes = garments.Count == 0 && said.Length == 0 && Count(localizer["Public.Guide.GarmentWords"]) > 0;
        return isOnlyClothes ? null : new(product, color, numbers, said.Length > 0 ? said : possible, garments, canAsk);
    }
}

/// <summary>In the order in which they are offered.</summary>
internal enum LengthGuideTopic
{
    Garment,
    Curtain,
    Tablecloth,
}
