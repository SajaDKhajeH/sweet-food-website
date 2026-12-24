namespace Orak.Modules.Shop.Services;

/// <summary>What a visitor looks for in the catalogue. Everything that is given has to be true of a product.</summary>
public sealed record ShopCatalogFilter
{
    public static readonly ShopCatalogFilter None = new();

    public Guid? CategoryId { get; init; }

    /// <summary>As typed. Each of its words has to be in the name, composition, use, category or a colour.</summary>
    public string? Search { get; init; }

    /// <summary>One of them is enough, as long as it can be bought: a size that is sold out helps nobody.</summary>
    public IReadOnlyCollection<string> Sizes { get; init; } = [];

    /// <summary>Names, or members of <see cref="ColorFamily"/>. One of them is enough.</summary>
    public IReadOnlyCollection<string> Colors { get; init; } = [];

    /// <summary>One of them is enough.</summary>
    public IReadOnlyCollection<string> Materials { get; init; } = [];

    /// <summary>One of them is enough.</summary>
    public IReadOnlyCollection<string> Usages { get; init; } = [];

    public decimal? MinPriceToman { get; init; }

    public decimal? MaxPriceToman { get; init; }

    /// <summary>Only what is cheaper than usual now, whatever quantity somebody takes.</summary>
    public bool OnlyOnSale { get; init; }

    /// <summary>With colours, in one of those.</summary>
    public bool OnlyAvailable { get; init; }
}
