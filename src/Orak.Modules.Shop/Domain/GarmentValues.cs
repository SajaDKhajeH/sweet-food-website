namespace Orak.Modules.Shop.Domain;

/// <summary>What only a garment has; validated.</summary>
/// <param name="SizeChartId">One of the shop.</param>
/// <param name="Fit">How it sits.</param>
/// <param name="Stretch">How far it gives.</param>
/// <param name="Sheerness">Whether the body shows through.</param>
/// <param name="ModelHeightCm">Of the person in the pictures.</param>
/// <param name="ModelSize">What that person wears.</param>
/// <param name="AskedMeasures">Of a buyer who wants it sewn to measure.</param>
/// <param name="PreparationDays">Working days to sew it to measure.</param>
/// <param name="SewingExtraRial">What one costs more when it is sewn to measure.</param>
/// <param name="MatchIds">Products to wear with it.</param>
internal sealed record GarmentValues(
    Guid? SizeChartId,
    GarmentFit? Fit,
    GarmentStretch? Stretch,
    GarmentSheerness? Sheerness,
    int? ModelHeightCm,
    string? ModelSize,
    BodyMeasure AskedMeasures,
    int? PreparationDays,
    decimal? SewingExtraRial,
    IReadOnlyList<Guid> MatchIds)
{
    /// <summary>Of everything that is not a garment.</summary>
    public static readonly GarmentValues None = new(null, null, null, null, null, null, BodyMeasure.None, null, null, []);
}
