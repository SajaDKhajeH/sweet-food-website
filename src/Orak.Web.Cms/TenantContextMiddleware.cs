using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Cms;

/// <summary>
/// Sets the tenant context of a request from the session's claim (MULTITENANCY.md §2). Blazor circuits get theirs
/// from <see cref="TenantCircuitHandler"/>. Pages of another vertical end here with a 404.
/// </summary>
internal sealed class TenantContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ITenantDirectory tenants, ITenantContextAccessor tenantContext, CmsRoutes routes)
    {
        // Open endpoints act for nobody's tenant: a login posted over a session must not be audited as that tenant's.
        // Without a claim or a tenant row there is no context, and tenant data stays out of reach.
        if (context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null
            && !context.Request.Path.StartsWithSegments("/health")
            && Guid.TryParse(context.User.FindFirstValue(OrakClaimTypes.TenantId), out var tenantId)
            && await tenants.FindAsync(tenantId, context.RequestAborted) is { } tenant)
        {
            tenantContext.Set(tenant);
            if (!routes.Exists(context.Request.Path.Value!))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }

        await next(context);
    }
}
