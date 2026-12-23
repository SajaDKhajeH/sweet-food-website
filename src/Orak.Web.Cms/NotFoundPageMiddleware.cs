using System.Text.Encodings.Web;
using Microsoft.Extensions.Localization;
using Orak.Web.Common;

namespace Orak.Web.Cms;

/// <summary>
/// Says in words that a page was not found, with a way back. A page that is missing, one of another tenant and one
/// the user may not see all look the same (SECURITY.md §3); the status stays 404.
/// </summary>
internal sealed class NotFoundPageMiddleware(RequestDelegate next, HtmlEncoder encoder, IStringLocalizer<SharedResource> localizer)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);

        var (request, response) = (context.Request, context.Response);
        if (response.StatusCode != StatusCodes.Status404NotFound
            || response.HasStarted
            || response.ContentLength is not null
            || response.ContentType is not null
            || !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
            || !request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var page = new PlainPageContent(
            localizer["Cms.NotFound.Title"],
            localizer["Error.NotFound.Plate"],
            PlainPageContent.Number,
            [encoder.Encode(localizer["Cms.NotFound.Text"])])
        {
            Links = [($"{request.PathBase}/", localizer["Cms.NotFound.Home"])],
        };
        await PlainPage.WriteAsync(response, encoder, page, context.RequestAborted);
    }
}
