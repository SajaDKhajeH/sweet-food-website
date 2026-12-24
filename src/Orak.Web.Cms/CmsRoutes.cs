using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Web.Cms;

/// <summary>Whether a page of the CMS exists for the current tenant: those of other verticals do not (ADR-0006).</summary>
internal sealed class CmsRoutes(ITenantContext tenantContext, IVerticalCatalog verticals, TenantModules modules)
{
    /// <summary>Whether the shop sells fabric; if not, nothing in the panel speaks of metres.</summary>
    public bool HasFabric => !modules.Lacks(VerticalModule.Fabric);

    /// <summary>Whether the shop sells clothing, which comes in sizes.</summary>
    public bool HasClothing => modules.Has(VerticalModule.Clothing);

    /// <param name="path">A decoded path. Without a tenant the policy of the page alone decides.</param>
    public bool Exists(string path) =>
        tenantContext.Tenant is not { } tenant || verticals.Get(tenant.Vertical).AllowsCmsPath(path);
}
