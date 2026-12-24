using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;

namespace Orak.Web.Public;

/// <summary>What the address of a list asks for, as the visitor typed or chose it. Empty fields of the form are null.</summary>
internal sealed record ProductListQuery
{
    public const string SearchName = "q";
    public const string CategoryName = "category";
    public const string ColorName = "color";
    public const string MaterialName = "material";
    public const string UsageName = "usage";
    public const string SizeName = "size";
    public const string MinPriceName = "min";
    public const string MaxPriceName = "max";
    public const string AvailableName = "available";
    public const string SaleName = "sale";
    public const string SortName = "sort";
    public const string PageName = "page";

    private const int MaxChoices = 20;

    public static readonly ProductListQuery None = new();

    public string? Search { get; init; }

    /// <summary>The slug; only for the list of all products.</summary>
    public string? Category { get; init; }

    public IReadOnlyList<string> Colors { get; init; } = [];

    public IReadOnlyList<string> Materials { get; init; } = [];

    public IReadOnlyList<string> Usages { get; init; } = [];

    /// <summary>In a shop for clothing.</summary>
    public IReadOnlyList<string> Sizes { get; init; } = [];

    /// <summary>In Toman, as typed.</summary>
    public string? MinPrice { get; init; }

    /// <inheritdoc cref="MinPrice"/>
    public string? MaxPrice { get; init; }

    public bool OnlyAvailable { get; init; }

    public bool OnlyOnSale { get; init; }

    /// <summary>Null for the order the list has by itself.</summary>
    public ShopProductSort? Sort { get; init; }

    /// <summary>Whether it is more than another order of the same products.</summary>
    public bool IsFiltered => FilterCount > 0 || Search is not null;

    /// <summary>Without the search, which has a form of its own.</summary>
    public int FilterCount => Colors.Count + Materials.Count + Usages.Count + Sizes.Count
        + new[] { Category is not null, MinPrice is not null || MaxPrice is not null, OnlyAvailable, OnlyOnSale }.Count(isGiven => isGiven);

    /// <summary>What the menu calls the discounts, in any order.</summary>
    public bool IsSale => OnlyOnSale && FilterCount == 1 && Search is null;

    /// <summary>Null when it is not given, or not a number (<see cref="IsUnreadable"/>).</summary>
    public decimal? MinPriceToman => Prices().Min;

    /// <inheritdoc cref="MinPriceToman"/>
    public decimal? MaxPriceToman => Prices().Max;

    public static bool IsUnreadable(string? price) => price is not null && !PersianNumber.TryParse(price, out _);

    public static ProductListQuery From(IQueryCollection query)
    {
        return new ProductListQuery
        {
            Search = Text(SearchName),
            Category = Text(CategoryName),
            Colors = Choices(ColorName),
            Materials = Choices(MaterialName),
            Usages = Choices(UsageName),
            Sizes = Choices(SizeName),
            MinPrice = Text(MinPriceName),
            MaxPrice = Text(MaxPriceName),
            OnlyAvailable = Text(AvailableName) is not null,
            OnlyOnSale = Text(SaleName) is not null,
            Sort = ShopAddress.Sort(query[SortName]),
        };

        string? Text(string name) => Clean(query[name].FirstOrDefault());

        List<string> Choices(string name) => [.. query[name].Select(Clean).OfType<string>().Distinct().Take(MaxChoices)];
    }

    public ShopCatalogFilter ToFilter(Guid? categoryId) => new()
    {
        CategoryId = categoryId,
        Search = Search,
        Colors = Colors,
        Materials = Materials,
        Usages = Usages,
        Sizes = Sizes,
        MinPriceToman = MinPriceToman,
        MaxPriceToman = MaxPriceToman,
        OnlyAvailable = OnlyAvailable,
        OnlyOnSale = OnlyOnSale,
    };

    private static string? Clean(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text.Length <= SearchText.MaxLength ? text : text[..SearchText.MaxLength];
    }

    // The two the wrong way round are still a range.
    private (decimal? Min, decimal? Max) Prices()
    {
        var min = PersianNumber.TryParse(MinPrice, out var low) ? low : (decimal?)null;
        var max = PersianNumber.TryParse(MaxPrice, out var high) ? high : (decimal?)null;
        return min > max ? (max, min) : (min, max);
    }
}
