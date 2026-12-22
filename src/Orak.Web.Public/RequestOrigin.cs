namespace Orak.Web.Public;

internal static class RequestOrigin
{
    /// <returns>Scheme and host for absolute addresses, without a slash at the end.</returns>
    public static string Origin(this HttpRequest request) => $"{request.Scheme}://{request.Host.ToUriComponent()}";
}
