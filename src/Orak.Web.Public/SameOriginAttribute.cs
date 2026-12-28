using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Orak.Web.Public;

/// <summary>
/// Refuses a form that another site sent (SECURITY.md §4). For pages with <see cref="IgnoreAntiforgeryTokenAttribute"/>:
/// a token would set a cookie on every page that has a form. Refuses one that cannot be read as well: the handler would be
/// called without anything, not even with what stands in the address.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class SameOriginAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        {
            return;
        }

        // Browsers send Origin with every POST; Referer is for the old ones.
        var sender = request.Headers.Origin.Count > 0 ? request.Headers.Origin.ToString() : request.Headers.Referer.ToString();
        if (!Uri.TryCreate(sender, UriKind.Absolute, out var origin)
            || !origin.Authority.Equals(request.Host.ToUriComponent(), StringComparison.OrdinalIgnoreCase))
        {
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
            return;
        }

        if (request.HasFormContentType)
        {
            try
            {
                await request.ReadFormAsync(context.HttpContext.RequestAborted);
            }
            catch (InvalidDataException)
            {
                context.Result = new BadRequestResult();
            }
        }
    }
}
