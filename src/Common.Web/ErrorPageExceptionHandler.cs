using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Common;

/// <summary>Logs unhandled exceptions and answers with a generic Persian page; never a stack trace.</summary>
internal sealed class ErrorPageExceptionHandler(
    IStringLocalizer<SharedResource> localizer,
    HtmlEncoder encoder,
    ILogger<ErrorPageExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var level = exception is TenantIsolationException ? LogLevel.Critical : LogLevel.Error;
        logger.Log(level, exception, "Unhandled exception (correlation id {CorrelationId})", httpContext.TraceIdentifier);

        var title = encoder.Encode(localizer["Error.Page.Title"]);
        var message = encoder.Encode(localizer["Error.Page.Message"]);
        var label = encoder.Encode(localizer["Error.Page.CorrelationId"]);
        var id = encoder.Encode(httpContext.TraceIdentifier);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        httpContext.Response.ContentType = "text/html; charset=utf-8";
        httpContext.Response.Headers.CacheControl = "no-store";
        await httpContext.Response.WriteAsync(
            $"""
            <!DOCTYPE html>
            <html lang="fa" dir="rtl">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{title}</title><link rel="stylesheet" href="/css/site.css"></head>
            <body><main class="container"><h1>{title}</h1><p>{message}</p><p>{label} <bdi>{id}</bdi></p></main></body>
            </html>
            """,
            cancellationToken);

        return true;
    }
}
