using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>The addresses of a buyer's account (SHOP.md §2).</summary>
internal static class AccountAddress
{
    public const string Orders = "/account";

    public const string Login = "/account/login";

    public const string Code = "/account/code";

    public const string Addresses = "/account/addresses";

    public const string NewAddress = Addresses + "/new";

    public const string CodeResend = "Resend";

    public const string LogoutHandler = Orders + "?handler=Logout";

    public const string LogoutAllHandler = Orders + "?handler=LogoutAll";

    /// <summary>
    /// Of the sign-in: the buyer goes on to the checkout. This and <see cref="ReviewName"/> are the only targets, so that no
    /// address can be made up.
    /// </summary>
    public const string CheckoutName = "checkout";

    /// <summary>Of the sign-in: the buyer goes on to review the product with this slug, on this site in any case.</summary>
    public const string ReviewName = "review";

    /// <summary>Of the orders: which of them.</summary>
    public const string FilterName = "show";

    public static string OrdersPage(BuyerOrderFilter filter, int page = 1)
    {
        string?[] values =
        [
            filter == BuyerOrderFilter.All ? null : $"{FilterName}={filter.ToString().ToLowerInvariant()}",
            page > 1 ? FormattableString.Invariant($"page={page}") : null,
        ];
        var query = string.Join('&', values.OfType<string>());
        return query.Length == 0 ? Orders : $"{Orders}?{query}";
    }

    /// <summary>All of them when the address names something else.</summary>
    public static BuyerOrderFilter Filter(string? name) =>
        Enum.GetValues<BuyerOrderFilter>().FirstOrDefault(f => f.ToString().Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <param name="checkout">The buyer goes on to the checkout.</param>
    /// <param name="review">Or else to the review of this product, a slug.</param>
    /// <param name="more">Of the query as well.</param>
    public static string LoginFor(bool checkout, string? review = null, string? more = null) => For(Login, checkout, review, more);

    /// <inheritdoc cref="LoginFor"/>
    public static string CodeFor(bool checkout, string? review = null, string? more = null) => For(Code, checkout, review, more);

    /// <inheritdoc cref="LoginFor"/>
    public static string ResendFor(bool checkout, string? review = null) => For(Code, checkout, review, $"handler={CodeResend}");

    /// <summary>Where a buyer goes who is signed in now.</summary>
    public static string After(bool checkout, string? review = null) =>
        checkout ? ShopAddress.Checkout
        : string.IsNullOrEmpty(review) ? Orders
        : ShopAddress.Review(review);

    public static string Edit(Guid address) => $"{Addresses}/{address:N}";

    public static string AddressesAfter(AddressNotice notice) =>
        notice == AddressNotice.None ? Addresses : $"{Addresses}?done={notice}";

    public static string Use(Guid address) => $"{Addresses}?handler=Use&id={address:N}";

    public static string Delete(Guid address) => $"{Addresses}?handler=Delete&id={address:N}";

    private static string For(string path, bool checkout, string? review, string? more)
    {
        string?[] values =
        [
            more,
            checkout ? $"{CheckoutName}=true" : null,
            checkout || string.IsNullOrEmpty(review) ? null : $"{ReviewName}={Uri.EscapeDataString(review)}",
        ];
        var query = string.Join('&', values.OfType<string>());
        return query.Length == 0 ? path : $"{path}?{query}";
    }
}
