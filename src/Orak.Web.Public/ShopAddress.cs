using System.Globalization;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>The addresses of SHOP.md §2, encoded.</summary>
internal static class ShopAddress
{
    public const string All = "/shop";

    public const string Cart = "/cart";

    public const string CartAdd = Cart + "?handler=Add";

    /// <summary>Of the cart: the variant that has just been added.</summary>
    public const string AddedName = "added";

    public const string CartUpdate = Cart + "?handler=Update";

    public const string CartRemove = Cart + "?handler=Remove";

    public const string Checkout = "/checkout";

    /// <summary>Goes back to the field of the code.</summary>
    public const string CheckoutCode = Checkout + "?handler=" + CodeHandler + "#code";

    /// <summary>Of the checkout: changes the code and orders nothing.</summary>
    public const string CodeHandler = "Code";

    /// <summary>Of a product: the variant to show.</summary>
    public const string ColorName = "color";

    /// <summary>Of a product: the variant with the chosen size, which goes along to another colour.</summary>
    public const string SizeName = "variant";

    /// <summary>Of a product: what the buyer typed.</summary>
    public const string QuantityName = "quantity";

    public const string PaymentReturn = Checkout + "/return";

    public static string Added(Guid variant) => $"{Cart}?{AddedName}={variant:N}";

    public static string Order(string accessToken, PaymentNotice notice = PaymentNotice.None) =>
        $"/order/{accessToken}{(notice == PaymentNotice.None ? null : $"?payment={notice}")}";

    public static string Pay(string accessToken) => $"/order/{accessToken}?handler=Pay";

    /// <summary>A photo of a garment that is sewn for this order.</summary>
    public static string OrderPhoto(string accessToken, Guid photo, string variant) => $"/order/{accessToken}/photo/{photo:N}/{variant}";

    public static string Category(string slug) => $"{ShopPath.Category}{Uri.EscapeDataString(slug)}";

    public static string Product(string slug) => $"{ShopPath.Product}{Uri.EscapeDataString(slug)}";

    public static string Color(string slug, Guid variant) => $"{Product(slug)}?{ColorName}={variant:N}";

    /// <summary>Where the colours of a product are; the chosen one comes with the form.</summary>
    public static string Colors(string slug) => $"{Product(slug)}#colors";

    /// <summary>The product page with a quantity typed in, which it checks.</summary>
    /// <param name="slug">Of the product.</param>
    /// <param name="variant">What was chosen.</param>
    /// <param name="hasSize">Whether that is a size as well.</param>
    /// <param name="quantity">As typed.</param>
    public static string Quantity(string slug, Guid variant, bool hasSize, string? quantity) =>
        $"{Color(slug, variant)}{(hasSize ? $"&{SizeName}={variant:N}" : null)}&{QuantityName}={Uri.EscapeDataString(quantity ?? string.Empty)}";

    /// <summary>Where a visitor leaves a number for what is sold out.</summary>
    /// <param name="slug">Of the product.</param>
    /// <param name="variant">What is chosen already.</param>
    public static string StockAlert(string slug, Guid? variant = null) =>
        $"{Product(slug)}/alert{(variant is null ? null : $"?{SizeName}={variant:N}")}";

    /// <summary>Of the page with all reviews of a product: only those with so many.</summary>
    public const string StarsName = "stars";

    /// <summary>Of the page with all reviews of a product.</summary>
    public const string PageName = "page";

    /// <summary>All reviews of a product.</summary>
    /// <param name="slug">Of the product.</param>
    /// <param name="stars">Only those with so many.</param>
    /// <param name="page">Counted from 1.</param>
    public static string Reviews(string slug, int? stars = null, int page = 1)
    {
        string?[] values =
        [
            stars is null ? null : FormattableString.Invariant($"{StarsName}={stars}"),
            page > 1 ? FormattableString.Invariant($"{PageName}={page}") : null,
        ];
        var query = string.Join('&', values.OfType<string>());
        return $"{Product(slug)}/reviews{(query.Length == 0 ? null : "?")}{query}";
    }

    /// <summary>Leads a buyer to the form for what was bought.</summary>
    public static string Review(string slug) => $"{Product(slug)}/review";

    /// <summary>The form about a line of an order.</summary>
    public static string OrderReview(string accessToken, int lineNumber) =>
        FormattableString.Invariant($"/order/{accessToken}/review/{lineNumber}");

    public static string OrderReviewDelete(string accessToken, int lineNumber) => $"{OrderReview(accessToken, lineNumber)}?handler=Delete";

    /// <summary>The product page with a colour and size chosen.</summary>
    public static string Variant(string slug, Guid variant) => $"{Color(slug, variant)}&{SizeName}={variant:N}";

    public static string Page(string slug) => $"{ShopPath.Page}{Uri.EscapeDataString(slug)}";

    /// <summary>What is cheaper than usual now.</summary>
    public static string OnSale => List(All, ProductListQuery.None with { OnlyOnSale = true }, 1);

    /// <summary>What is for one use.</summary>
    public static string Usage(string usage) => List(All, ProductListQuery.None with { Usages = [usage] }, 1);

    /// <summary>What can be bought in one size.</summary>
    public static string Size(string size) => List(All, ProductListQuery.None with { Sizes = [size] }, 1);

    /// <param name="path">The address of a list.</param>
    /// <param name="query">What to keep of the choices of the visitor.</param>
    /// <param name="page">Counted from 1.</param>
    public static string List(string path, ProductListQuery query, int page)
    {
        var values = new List<(string Name, string? Value)>
        {
            (ProductListQuery.SearchName, query.Search),
            (ProductListQuery.CategoryName, query.Category),
            (ProductListQuery.MinPriceName, query.MinPrice),
            (ProductListQuery.MaxPriceName, query.MaxPrice),
            (ProductListQuery.SaleName, query.OnlyOnSale ? "1" : null),
            (ProductListQuery.AvailableName, query.OnlyAvailable ? "1" : null),
            (ProductListQuery.SortName, Name(query.Sort)),
            (ProductListQuery.PageName, page > 1 ? page.ToString(CultureInfo.InvariantCulture) : null),
        };
        values.InsertRange(2, query.Sizes.Select(s => (ProductListQuery.SizeName, (string?)s)));
        values.InsertRange(2, query.Colors.Select(c => (ProductListQuery.ColorName, (string?)c)));
        values.InsertRange(2, query.Usages.Select(u => (ProductListQuery.UsageName, (string?)u)));
        values.InsertRange(2, query.Materials.Select(m => (ProductListQuery.MaterialName, (string?)m)));
        var text = string.Join('&', values.Where(v => v.Value is not null).Select(v => $"{v.Name}={Uri.EscapeDataString(v.Value!)}"));
        return text.Length == 0 ? path : $"{path}?{text}";
    }

    public static ShopProductSort? Sort(string? name) => name switch
    {
        "price" => ShopProductSort.PriceAscending,
        "price-desc" => ShopProductSort.PriceDescending,
        _ => null,
    };

    public static string? Name(ShopProductSort? sort) => sort switch
    {
        ShopProductSort.PriceAscending => "price",
        ShopProductSort.PriceDescending => "price-desc",
        _ => null,
    };
}
