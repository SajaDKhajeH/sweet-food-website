using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>The cart of a visitor, kept in the browser only.</summary>
internal static class CartCookie
{
    public const string Name = "orak.cart";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    public static ShopCart Read(HttpRequest request) => ShopCart.Parse(request.Cookies[Name]);

    /// <summary>Starts the lifetime again.</summary>
    public static void Write(HttpResponse response, ShopCart cart)
    {
        var options = new CookieOptions
        {
            HttpOnly = true,
            Secure = response.HttpContext.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            MaxAge = Lifetime,
        };
        if (cart.Entries.Count == 0)
        {
            options.MaxAge = null;
            response.Cookies.Delete(Name, options);
            return;
        }

        response.Cookies.Append(Name, cart.ToString(), options);
    }
}
