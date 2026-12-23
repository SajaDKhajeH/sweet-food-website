using System.Text.Json;
using System.Text.Json.Serialization;
using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>What the guide of lengths reckons with (METRE-PICKER.md §6).</summary>
/// <param name="Garments">One for each <see cref="GarmentKind"/>, in its order.</param>
/// <param name="SizePercents">What a size takes more than the smallest, one for each of the sizes.</param>
/// <param name="PatternPercent">What checks, stripes and patterns of one direction take more.</param>
public sealed record LengthGuideNumbers(IReadOnlyList<GarmentLength> Garments, IReadOnlyList<int> SizePercents, int PatternPercent)
{
    /// <summary>To 40, 42 and 44, 46 and 48, 50 and 52, above.</summary>
    public const int SizeCount = 5;

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Estimates of the designer, until a tailor has confirmed or changed them (PRODUCT.md, Q-28).</summary>
    public static LengthGuideNumbers First { get; } = new(
        [
            new(GarmentKind.Blouse, 2, 1.6m),
            new(GarmentKind.ShortCoat, 2.6m, 2),
            new(GarmentKind.LongCoat, 3.6m, 2.8m),
            new(GarmentKind.Dress, 2.8m, 2.2m),
            new(GarmentKind.StraightSkirt, 1.5m, 1.1m),
            new(GarmentKind.FlaredSkirt, 3.2m, 2.4m),
            new(GarmentKind.Trousers, 2.2m, 1.3m),
            new(GarmentKind.Jacket, 2.4m, 1.8m),
            new(GarmentKind.MensShirt, 2.4m, 1.9m),
        ],
        [0, 0, 10, 20, 35],
        10);

    internal string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>A garment that was not known yet when the numbers were stored has its first ones.</summary>
    internal static LengthGuideNumbers FromJson(string json)
    {
        var stored = JsonSerializer.Deserialize<LengthGuideNumbers>(json, Json);
        return new(
            [.. First.Garments.Select(first => stored?.Garments?.FirstOrDefault(g => g.Kind == first.Kind) ?? first)],
            stored?.SizePercents is { Count: SizeCount } sizes ? sizes : First.SizePercents,
            stored?.PatternPercent ?? First.PatternPercent);
    }
}

/// <param name="Kind">What is sewn.</param>
/// <param name="Narrow">Metres of a fabric that is 110 cm wide, for the smallest size.</param>
/// <param name="Wide">The same of one that is 150 cm wide.</param>
/// <param name="IsShown">Whether buyers are offered it.</param>
public sealed record GarmentLength(GarmentKind Kind, decimal Narrow, decimal Wide, bool IsShown = true);
