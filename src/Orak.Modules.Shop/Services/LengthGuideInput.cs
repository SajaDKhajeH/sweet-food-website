using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>The form of the guide of lengths, as typed.</summary>
public sealed class LengthGuideInput
{
    public bool IsShown { get; set; } = true;

    /// <summary>One for each <see cref="GarmentKind"/>.</summary>
    public List<GarmentLengthInput> Garments { get; set; } = [];

    /// <summary>One for each size.</summary>
    public List<SizePercentInput> Sizes { get; set; } = [];

    public string? PatternPercent { get; set; }

    /// <summary>Of the row that was read; null while there is none.</summary>
    public byte[]? Version { get; set; }

    /// <summary>The name of a field in a list, for errors.</summary>
    public static string FieldOf(string list, int index, string property) => $"{list}-{index}-{property}";
}

public sealed class GarmentLengthInput
{
    public GarmentKind Kind { get; set; }

    public bool IsShown { get; set; }

    public string? Narrow { get; set; }

    public string? Wide { get; set; }
}

public sealed class SizePercentInput
{
    public string? Percent { get; set; }
}
