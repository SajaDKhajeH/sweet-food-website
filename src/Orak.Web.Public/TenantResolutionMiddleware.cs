using System.Text.Encodings.Web;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.Extensions.Localization;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>
/// Sets the tenant context of a request from its host, the only tenant input of the public app (ADR-0003). A host
/// that leads to no tenant gets a generic 404 before anything else runs. A route of another vertical is as missing as any
/// unknown path (ADR-0006).
/// </summary>
internal sealed class TenantResolutionMiddleware(
    RequestDelegate next,
    IVerticalCatalog verticals,
    IStringLocalizer<SharedResource> localizer,
    HtmlEncoder encoder)
{
    public async Task InvokeAsync(HttpContext context, IDomainResolver domains, ITenantContextAccessor tenantContext)
    {
        if (!NeedsTenant(context))
        {
            await next(context);
            return;
        }

        if (await domains.ResolveAsync(context.Request.Host.Host, context.RequestAborted) is not { } tenant)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.Headers["X-Robots-Tag"] = "noindex";
            await PlainPage.WriteAsync(
                context.Response,
                encoder,
                localizer["Error.UnknownHost.Title"],
                [encoder.Encode(localizer["Error.UnknownHost.Message"])],
                context.RequestAborted);
            return;
        }

        tenantContext.Set(tenant);
        if (!verticals.Get(tenant.Vertical).AllowsPublicPath(context.Request.Path.Value ?? string.Empty))
        {
            // Without its endpoint the request ends where one for an unknown path does.
            context.SetEndpoint(null);
        }

        await next(context);
    }

    // Health probes must answer without a database. The files shipped with the app are the same for every tenant,
    // and the pages shown without one use them.
    private static bool NeedsTenant(HttpContext context) =>
        !context.Request.Path.StartsWithSegments("/health")
        && context.GetEndpoint()?.Metadata.GetMetadata<StaticAssetDescriptor>() is null;
}
