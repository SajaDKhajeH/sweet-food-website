namespace Orak.SharedKernel.Authorization;

/// <summary>Policy names (SECURITY.md §3). <see cref="Permissions.PolicyRoles"/> says which roles pass each.</summary>
public static class Policies
{
    public const string RequireSuperAdmin = "RequireSuperAdmin";
    public const string RequireTenantOwner = "RequireTenantOwner";
    public const string RequireTenantStaff = "RequireTenantStaff";
}
