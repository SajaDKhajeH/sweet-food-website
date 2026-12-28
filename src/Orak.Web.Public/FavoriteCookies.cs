using System.Globalization;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>What a browser keeps of the favourites (ADR-0030).</summary>
internal static class FavoriteCookies
{
    /// <summary>The products of a guest. Not sent to other pages than those of the favourites.</summary>
    private const string ListName = "orak.favorites";

    /// <summary>For scripts: how many there are. Without it a page does not ask for them.</summary>
    private const string CountName = "orak.favorites-count";

    /// <summary>There may be some, but nobody has counted them yet.</summary>
    private const string Unknown = "new";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(180);

    public static FavoriteList ReadGuest(HttpRequest request) => FavoriteList.Parse(request.Cookies[ListName]);

    /// <summary>Starts the lifetime again; an empty list is removed.</summary>
    public static void WriteGuest(HttpResponse response, FavoriteList list) =>
        Write(response, ListName, list.Products.Count == 0 ? null : list.ToString(), FavoriteAddress.List, isForScripts: false);

    /// <param name="response">Of the page.</param>
    /// <param name="count">How many of them visitors can see.</param>
    /// <param name="isSignedIn">
    /// A buyer without favourites on this device may have added some on another one, so the pages go on asking.
    /// </param>
    public static void WriteCount(HttpResponse response, int count, bool isSignedIn) =>
        Write(response, CountName, count == 0 && !isSignedIn ? null : count.ToString(CultureInfo.InvariantCulture), "/", isForScripts: true);

    /// <summary>After signing in: the account may have favourites this browser does not know of.</summary>
    public static void AskAgain(HttpResponse response) => Write(response, CountName, Unknown, "/", isForScripts: true);

    /// <summary>After signing out. The list itself is in the account.</summary>
    public static void ForgetCount(HttpResponse response) => Write(response, CountName, null, "/", isForScripts: true);

    private static void Write(HttpResponse response, string name, string? value, string path, bool isForScripts)
    {
        var options = new CookieOptions
        {
            HttpOnly = !isForScripts,
            Secure = response.HttpContext.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = path,
            MaxAge = value is null ? null : Lifetime,
        };
        if (value is null)
        {
            response.Cookies.Delete(name, options);
        }
        else
        {
            response.Cookies.Append(name, value, options);
        }
    }
}
