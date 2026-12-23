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
        // A request nobody could answer, such as one with a broken or endless body. It must not look like a fault of ours.
        var refused = exception as BadHttpRequestException;
        var level = exception is TenantIsolationException ? LogLevel.Critical : refused is null ? LogLevel.Error : LogLevel.Information;
        logger.Log(level, exception, "Unhandled exception (correlation id {CorrelationId})", httpContext.TraceIdentifier);

        httpContext.Response.StatusCode = refused?.StatusCode ?? StatusCodes.Status500InternalServerError;
        httpContext.Response.Headers["X-Robots-Tag"] = "noindex";
        await PlainPage.WriteAsync(
            httpContext.Response,
            encoder,
            new PlainPageContent(
                localizer["Error.Page.Title"],
                localizer["Error.Page.Plate"],
                PlainPageContent.Loose,
                [
                    encoder.Encode(localizer["Error.Page.Message"]),
                    $"{encoder.Encode(localizer["Error.Page.CorrelationId"])} <bdi>{encoder.Encode(httpContext.TraceIdentifier)}</bdi>",
                ])
            {
                Links = [(string.Empty, localizer["Error.Page.Retry"]), ($"{httpContext.Request.PathBase}/", localizer["Public.NotFound.Home"])],
            },
            cancellationToken);

        return true;
    }
}
