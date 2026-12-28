using System.Collections.Frozen;
using System.Collections.Immutable;
using Orak.SharedKernel.Security;

namespace Orak.SharedKernel.Authorization;

/// <summary>
/// The authorization matrix, encoded here only. It must equal the table in SECURITY.md §3; change both together.
/// </summary>
public static class Permissions
{
    /// <summary>The roles that pass each policy; any one of them is enough.</summary>
    public static FrozenDictionary<string, ImmutableArray<string>> PolicyRoles { get; } =
        new Dictionary<string, ImmutableArray<string>>
        {
            [Policies.RequireSuperAdmin] = [Roles.SuperAdmin],
            [Policies.RequireTenantOwner] = [Roles.TenantOwner],
            [Policies.RequireTenantStaff] = [Roles.TenantOwner, Roles.TenantEditor],
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <exception cref="ArgumentOutOfRangeException">The permission is not in the matrix.</exception>
    public static string PolicyFor(Permission permission) => permission switch
    {
        Permission.ManagePlatform => Policies.RequireSuperAdmin,
        Permission.EnterTenantSupport => Policies.RequireSuperAdmin,
        Permission.ManageTenantUsers => Policies.RequireTenantOwner,
        Permission.EditSiteSettings => Policies.RequireTenantOwner,
        Permission.EditTheme => Policies.RequireTenantOwner,
        Permission.EditMenus => Policies.RequireTenantStaff,
        Permission.ManageDomains => Policies.RequireTenantOwner,
        Permission.ViewSubscription => Policies.RequireTenantOwner,
        Permission.EditPages => Policies.RequireTenantStaff,
        Permission.PublishPages => Policies.RequireTenantStaff,
        Permission.DeletePages => Policies.RequireTenantOwner,
        Permission.EditMedia => Policies.RequireTenantStaff,
        Permission.EditCatalog => Policies.RequireTenantStaff,
        Permission.DeleteCatalog => Policies.RequireTenantOwner,
        Permission.EditShopSettings => Policies.RequireTenantOwner,
        Permission.HandleOrders => Policies.RequireTenantStaff,
        Permission.ModerateReviews => Policies.RequireTenantStaff,
        Permission.CancelOrders => Policies.RequireTenantOwner,
        Permission.HandleSubmissions => Policies.RequireTenantStaff,
        Permission.DeleteSubmissions => Policies.RequireTenantOwner,
        Permission.ReopenSubmissions => Policies.RequireTenantOwner,
        Permission.ViewTenantAuditLog => Policies.RequireTenantOwner,
        Permission.ViewSalesReports => Policies.RequireTenantOwner,
        Permission.ViewBuyers => Policies.RequireTenantOwner,
        Permission.ExportData => Policies.RequireTenantOwner,
        Permission.ChangeManyPrices => Policies.RequireTenantOwner,
        Permission.EditDiscounts => Policies.RequireTenantOwner,
        Permission.EditStudioSettings => Policies.RequireTenantOwner,

        // Never allow what nobody decided on.
        _ => throw new ArgumentOutOfRangeException(nameof(permission), permission, "Not in the authorization matrix."),
    };

    /// <exception cref="ArgumentOutOfRangeException">The permission is not in the matrix.</exception>
    public static ImmutableArray<string> RolesFor(Permission permission) => PolicyRoles[PolicyFor(permission)];
}
