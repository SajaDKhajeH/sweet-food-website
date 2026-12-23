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

    /// <summary>Of the sign-in: the buyer goes on to the checkout. There is no other target, so none can be made up.</summary>
    public const string CheckoutName = "checkout";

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

    public static string LoginFor(bool checkout) => For(Login, checkout);

    public static string CodeFor(bool checkout) => For(Code, checkout);

    public static string ResendFor(bool checkout) => $"{Code}?handler={CodeResend}{(checkout ? $"&{CheckoutName}=true" : null)}";

    /// <summary>Where a buyer goes who is signed in now.</summary>
    public static string After(bool checkout) => checkout ? ShopAddress.Checkout : Orders;

    public static string Edit(Guid address) => $"{Addresses}/{address:N}";

    public static string AddressesAfter(AddressNotice notice) =>
        notice == AddressNotice.None ? Addresses : $"{Addresses}?done={notice}";

    public static string Use(Guid address) => $"{Addresses}?handler=Use&id={address:N}";

    public static string Delete(Guid address) => $"{Addresses}?handler=Delete&id={address:N}";

    private static string For(string path, bool checkout) => checkout ? $"{path}?{CheckoutName}=true" : path;
}
