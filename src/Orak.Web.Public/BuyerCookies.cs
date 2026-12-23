namespace Orak.Web.Public;

/// <summary>
/// The two secrets of a buyer in the browser (ADR-0019). Over HTTPS their names start with <c>__Host-</c>, so that no
/// other host of the domain can plant one; over plain HTTP browsers would refuse that name.
/// </summary>
internal static class BuyerCookies
{
    /// <summary>Of the session.</summary>
    public const string Session = "orak.buyer";

    /// <summary>Of the sign-in, between the number and the code.</summary>
    public const string Login = "orak.login";

    private const string HostPrefix = "__Host-";

    public static string? Read(HttpRequest request, string name) => request.Cookies[Name(request, name)];

    /// <param name="response">Of the page.</param>
    /// <param name="name">One of the two.</param>
    /// <param name="secret">What to keep.</param>
    /// <param name="lifetime">Null until the browser is closed.</param>
    public static void Write(HttpResponse response, string name, string secret, TimeSpan? lifetime = null) =>
        response.Cookies.Append(Name(response.HttpContext.Request, name), secret, Options(response, lifetime));

    public static void Delete(HttpResponse response, string name) =>
        response.Cookies.Delete(Name(response.HttpContext.Request, name), Options(response, null));

    private static string Name(HttpRequest request, string name) => request.IsHttps ? HostPrefix + name : name;

    private static CookieOptions Options(HttpResponse response, TimeSpan? lifetime) => new()
    {
        HttpOnly = true,
        Secure = response.HttpContext.Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        IsEssential = true,
        MaxAge = lifetime,
    };
}
