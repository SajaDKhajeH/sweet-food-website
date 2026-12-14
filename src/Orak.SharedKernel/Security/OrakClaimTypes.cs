namespace Orak.SharedKernel.Security;

/// <summary>Claims of a CMS session that more than one module reads.</summary>
public static class OrakClaimTypes
{
    /// <summary>The tenant of the signed-in user. A SuperAdmin has none (MULTITENANCY.md §2).</summary>
    public const string TenantId = "tenant_id";
}
