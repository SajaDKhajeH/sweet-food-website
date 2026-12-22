using Microsoft.AspNetCore.Diagnostics;
using Orak.Modules.Content.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public;

/// <summary>
/// Leads visitors of an address that was changed to the new one. Only where nothing was found, so pages that exist do not
/// pay for it.
/// </summary>
internal sealed class MovedPageMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext, IMovedPageReader movedPages)
    {
        await next(context);

        var (request, response) = (context.Request, context.Response);
        if (response.StatusCode != StatusCodes.Status404NotFound
            || response.HasStarted
            || context.Features.Get<IStatusCodeReExecuteFeature>() is not null
            || tenantContext.Tenant?.Status != TenantStatus.Active
            || !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
            || await movedPages.FindAsync(request.Path.Value!, context.RequestAborted) is not { } path)
        {
            return;
        }

        response.StatusCode = StatusCodes.Status301MovedPermanently;
        response.Headers.Location = new PathString(path).ToUriComponent() + request.QueryString.ToUriComponent();
    }
}
