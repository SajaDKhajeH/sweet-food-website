using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>What the page of a garment says besides what every product has.</summary>
/// <param name="Chart">Null without one.</param>
/// <param name="Fit">How it sits.</param>
/// <param name="Stretch">How far it gives.</param>
/// <param name="Sheerness">Whether the body shows through.</param>
/// <param name="ModelHeightCm">Of the person in the pictures.</param>
/// <param name="ModelSize">What that person wears.</param>
/// <param name="AskedMeasures">Of a buyer who wants it sewn to measure.</param>
/// <param name="PreparationDays">Working days to sew it to measure.</param>
/// <param name="SewnPrice">Of one that is sewn to measure; null when it costs the same.</param>
/// <param name="DepositPercent">What a buyer pays at once for that; null for all of it (ADR-0026).</param>
/// <param name="OffersStockAlerts">Whether visitors can leave their number for a size that is sold out.</param>
/// <param name="Matches">What to wear with it; only what visitors can see.</param>
public sealed record ShopGarmentDetails(
    ShopSizeChart? Chart,
    GarmentFit? Fit,
    GarmentStretch? Stretch,
    GarmentSheerness? Sheerness,
    int? ModelHeightCm,
    string? ModelSize,
    IReadOnlyList<BodyMeasure> AskedMeasures,
    int? PreparationDays,
    ProductPrice? SewnPrice,
    int? DepositPercent,
    bool OffersStockAlerts,
    IReadOnlyList<ShopProductCard> Matches);
