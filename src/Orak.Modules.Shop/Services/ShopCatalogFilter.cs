namespace Orak.Modules.Shop.Services;

/// <summary>What a visitor looks for in the catalogue. Everything that is given has to be true of a product.</summary>
public sealed record ShopCatalogFilter
{
    public static readonly ShopCatalogFilter None = new();

    public Guid? CategoryId { get; init; }

    /// <summary>As typed. Each of its words has to be in the name.</summary>
    public string? Search { get; init; }

    /// <summary>One of them is enough.</summary>
    public IReadOnlyCollection<string> Colors { get; init; } = [];

    /// <summary>One of them is enough.</summary>
    public IReadOnlyCollection<string> Materials { get; init; } = [];

    public decimal? MinPriceToman { get; init; }

    public decimal? MaxPriceToman { get; init; }

    /// <summary>With colours, in one of those.</summary>
    public bool OnlyAvailable { get; init; }
}
