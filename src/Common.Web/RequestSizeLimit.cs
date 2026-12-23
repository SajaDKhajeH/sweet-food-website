using Microsoft.AspNetCore.Http.Features;

namespace Orak.Web.Common;

/// <summary>
/// Refuses a body that is larger than any form of the app (SECURITY.md §6). The limit of the server is 30 MB, which
/// anybody could send again and again.
/// </summary>
internal sealed class RequestSizeLimit(RequestDelegate next, long maxBytes)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.ContentLength > maxBytes)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return Task.CompletedTask;
        }

        // One that does not say how long it is ends while it is read.
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = maxBytes;
        }

        return next(context);
    }
}
