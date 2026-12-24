using Orak.SharedKernel.Tenancy;

namespace Orak.SharedKernel.Verticals;

/// <summary>What the site of the current request has (ADR-0006).</summary>
public sealed class TenantModules(ITenantContext tenantContext, IVerticalCatalog verticals)
{
    /// <returns>False also where no site is known.</returns>
    public bool Has(VerticalModule module) => Current?.HasModule(module) ?? false;

    /// <returns>
    /// Whether the site is known not to have it. Background jobs know only the id of their tenant, so nothing is refused there.
    /// </returns>
    public bool Lacks(VerticalModule module) => !(Current?.HasModule(module) ?? true);

    private VerticalDefinition? Current => tenantContext.Tenant is { } tenant ? verticals.Get(tenant.Vertical) : null;
}
