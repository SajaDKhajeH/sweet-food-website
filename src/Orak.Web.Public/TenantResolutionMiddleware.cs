using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public;

/// <summary>
/// Sets the tenant context of a request from its host, the only tenant input of the public app (ADR-0003). A host
/// that leads to no tenant gets no context, and tenant data stays out of reach.
/// </summary>
internal sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IDomainResolver domains, ITenantContextAccessor tenantContext)
    {
        // Health probes must answer without a database.
        if (!context.Request.Path.StartsWithSegments("/health")
            && await domains.ResolveAsync(context.Request.Host.Host, context.RequestAborted) is { } tenant)
        {
            tenantContext.Set(tenant);
        }

        await next(context);
    }
}
