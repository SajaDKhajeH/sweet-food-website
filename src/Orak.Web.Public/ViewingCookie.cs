using Orak.Modules.Studio.Services;

namespace Orak.Web.Public;

/// <summary>
/// The ticket of a private link in the browser that entered its code (ADR-0023). It goes only to the pages of that link, so
/// one browser can hold the tickets of several.
/// </summary>
internal static class ViewingCookie
{
    private const string Name = "orak.viewing";

    // Over plain HTTP browsers would refuse it.
    private const string SecurePrefix = "__Secure-";

    public static string? Read(HttpRequest request) => request.Cookies[NameFor(request)];

    /// <param name="response">Of the page.</param>
    /// <param name="token">Of the link.</param>
    /// <param name="pass">What its code was worth.</param>
    public static void Write(HttpResponse response, string token, ViewingPass pass)
    {
        var request = response.HttpContext.Request;
        response.Cookies.Append(NameFor(request), pass.Ticket, new CookieOptions
        {
            HttpOnly = true,
            Secure = request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = StudioAddress.Viewing(token),
            Expires = pass.ExpiresAt,
        });
    }

    private static string NameFor(HttpRequest request) => request.IsHttps ? SecurePrefix + Name : Name;
}
