namespace Orak.Web.Public;

/// <summary>The headers of every response, error pages included (SECURITY.md §5).</summary>
internal sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        // Set as the response starts: the exception handler clears whatever was there before.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";

            // A page may have set its own.
            headers.TryAdd("Content-Security-Policy", Policy(null));
            headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            if (context.Request.IsHttps)
            {
                headers.StrictTransportSecurity = "max-age=31536000";
            }

            return Task.CompletedTask;
        });

        return next(context);
    }

    /// <param name="images">Another host for images, after a space.</param>
    /// <param name="frames">Hosts whose pages may be shown inside this one.</param>
    public static string Policy(string? images, string? frames = null) =>
        $"default-src 'self'; img-src 'self' data:{images}; style-src 'self'; script-src 'self'; {(frames is null ? null : $"frame-src {frames}; ")}object-src 'none'; base-uri 'self'; frame-ancestors 'none'";
}
