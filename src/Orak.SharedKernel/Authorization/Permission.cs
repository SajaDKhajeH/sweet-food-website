namespace Orak.SharedKernel.Authorization;

/// <summary>One member per row of the authorization matrix (SECURITY.md §3), which describes each.</summary>
public enum Permission
{
    ManagePlatform,
    EnterTenantSupport,
    ManageTenantUsers,
    EditSiteSettings,
    EditTheme,
    EditMenus,
    ManageDomains,
    ViewSubscription,
    EditPages,
    PublishPages,
    DeletePages,
    EditMedia,
    EditCatalog,
    DeleteCatalog,
    EditShopSettings,
    HandleOrders,
    CancelOrders,
    HandleSubmissions,
    DeleteSubmissions,
    ReopenSubmissions,
    ViewTenantAuditLog,
    ViewSalesReports,
    ViewBuyers,
    ExportData,
    ChangeManyPrices,
    EditDiscounts,
    EditStudioSettings,
    ModerateReviews,
}
