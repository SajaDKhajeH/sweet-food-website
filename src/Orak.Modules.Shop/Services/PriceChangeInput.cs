namespace Orak.Modules.Shop.Services;

/// <summary>How the prices of many products change at once.</summary>
public sealed class PriceChangeInput
{
    /// <summary>What a new price can be rounded to, in Toman; 1 leaves it as it is.</summary>
    public static readonly IReadOnlyList<int> RoundingChoices = [1, 1_000, 5_000, 10_000];

    /// <summary>Null for all products.</summary>
    public Guid? CategoryId { get; set; }

    public bool IsDecrease { get; set; }

    /// <summary>Percent, or a number of Toman for every unit.</summary>
    public bool IsPercent { get; set; } = true;

    /// <summary>As it was typed.</summary>
    public string? Value { get; set; }

    /// <summary>One of <see cref="RoundingChoices"/>.</summary>
    public int RoundToToman { get; set; } = 1_000;
}
