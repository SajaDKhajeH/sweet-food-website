using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>The addresses of SHOP.md §2, encoded.</summary>
internal static class ShopAddress
{
    public const string All = "/shop";

    public const string Cart = "/cart";

    public const string CartAdd = Cart + "?handler=Add";

    public const string CartUpdate = Cart + "?handler=Update";

    public const string CartRemove = Cart + "?handler=Remove";

    public const string Checkout = "/checkout";

    public const string PaymentReturn = Checkout + "/return";

    public static string Order(string accessToken, PaymentNotice notice = PaymentNotice.None) =>
        $"/order/{accessToken}{(notice == PaymentNotice.None ? null : $"?payment={notice}")}";

    public static string Pay(string accessToken) => $"/order/{accessToken}?handler=Pay";

    public static string Category(string slug) => $"{ShopPath.Category}{Uri.EscapeDataString(slug)}";

    public static string Product(string slug) => $"{ShopPath.Product}{Uri.EscapeDataString(slug)}";

    public static string Color(string slug, Guid variant) => $"{Product(slug)}?color={variant:N}";

    /// <summary>The product page with a quantity typed in, which it checks.</summary>
    public static string Quantity(string slug, Guid variant, string? quantity) =>
        $"{Color(slug, variant)}&quantity={Uri.EscapeDataString(quantity ?? string.Empty)}";

    public static string Page(string slug) => $"{ShopPath.Page}{Uri.EscapeDataString(slug)}";

    /// <param name="path">The address of a list.</param>
    /// <param name="sort">Null for the order the list has by itself.</param>
    /// <param name="page">Counted from 1.</param>
    public static string List(string path, ShopProductSort? sort, int page)
    {
        var query = string.Join('&', new[]
        {
            Name(sort) is { } name ? $"sort={name}" : null,
            page > 1 ? FormattableString.Invariant($"page={page}") : null,
        }.OfType<string>());
        return query.Length == 0 ? path : $"{path}?{query}";
    }

    public static ShopProductSort? Sort(string? name) => name switch
    {
        "price" => ShopProductSort.PriceAscending,
        "price-desc" => ShopProductSort.PriceDescending,
        _ => null,
    };

    private static string? Name(ShopProductSort? sort) => sort switch
    {
        ShopProductSort.PriceAscending => "price",
        ShopProductSort.PriceDescending => "price-desc",
        _ => null,
    };
}
