using Microsoft.Extensions.Localization;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Platform;

/// <summary>What the actions of the audit log are called. A test finds the actions that are recorded but not here.</summary>
internal static class AuditActionNames
{
    private static readonly Dictionary<string, Func<IStringLocalizer<SharedResource>, string>> Names = new(StringComparer.Ordinal)
    {
        ["User.LoginSucceeded"] = localizer => localizer["Cms.Audit.User.LoginSucceeded"],
        ["User.LoginFailed"] = localizer => localizer["Cms.Audit.User.LoginFailed"],
        ["User.Created"] = localizer => localizer["Cms.Audit.User.Created"],
        ["User.Renamed"] = localizer => localizer["Cms.Audit.User.Renamed"],
        ["User.Deactivated"] = localizer => localizer["Cms.Audit.User.Deactivated"],
        ["User.Activated"] = localizer => localizer["Cms.Audit.User.Activated"],
        ["User.PasswordRecovered"] = localizer => localizer["Cms.Audit.User.PasswordRecovered"],
        ["User.PasswordChanged"] = localizer => localizer["Cms.Audit.User.PasswordChanged"],
        ["User.MobileChanged"] = localizer => localizer["Cms.Audit.User.MobileChanged"],
        ["User.MobileFreed"] = localizer => localizer["Cms.Audit.User.MobileFreed"],
        ["User.PasswordReset"] = localizer => localizer["Cms.Audit.User.PasswordReset"],
        ["Tenant.Created"] = localizer => localizer["Cms.Audit.Tenant.Created"],
        ["Tenant.Renamed"] = localizer => localizer["Cms.Audit.Tenant.Renamed"],
        ["Tenant.SlugChanged"] = localizer => localizer["Cms.Audit.Tenant.SlugChanged"],
        ["Tenant.Activated"] = localizer => localizer["Cms.Audit.Tenant.Activated"],
        ["Tenant.Suspended"] = localizer => localizer["Cms.Audit.Tenant.Suspended"],
        ["Tenant.Reactivated"] = localizer => localizer["Cms.Audit.Tenant.Reactivated"],
        ["Tenant.Archived"] = localizer => localizer["Cms.Audit.Tenant.Archived"],
        ["TenantDomain.MadePrimary"] = localizer => localizer["Cms.Audit.TenantDomain.MadePrimary"],
        ["PlatformSettings.FooterCreditChanged"] = localizer => localizer["Cms.Audit.PlatformSettings.FooterCreditChanged"],
        ["PlatformSettings.SupportContactChanged"] = localizer => localizer["Cms.Audit.PlatformSettings.SupportContactChanged"],
        ["MediaAsset.Deleted"] = localizer => localizer["Cms.Audit.MediaAsset.Deleted"],
        ["SiteSettings.Updated"] = localizer => localizer["Cms.Audit.SiteSettings.Updated"],
        ["Announcement.Saved"] = localizer => localizer["Cms.Audit.Announcement.Saved"],
        ["Announcement.Removed"] = localizer => localizer["Cms.Audit.Announcement.Removed"],
        ["Export.Downloaded"] = localizer => localizer["Cms.Audit.Export.Downloaded"],
        ["ShopSettings.Updated"] = localizer => localizer["Cms.Audit.ShopSettings.Updated"],
        ["SewingStep.Recorded"] = localizer => localizer["Cms.Audit.SewingStep.Recorded"],
        ["SewingStep.Changed"] = localizer => localizer["Cms.Audit.SewingStep.Changed"],
        ["SewingStep.Undone"] = localizer => localizer["Cms.Audit.SewingStep.Undone"],
        ["ProductReview.Approved"] = localizer => localizer["Cms.Audit.ProductReview.Approved"],
        ["ProductReview.Rejected"] = localizer => localizer["Cms.Audit.ProductReview.Rejected"],
        ["ProductReview.Replied"] = localizer => localizer["Cms.Audit.ProductReview.Replied"],
        ["SizeChart.Saved"] = localizer => localizer["Cms.Audit.SizeChart.Saved"],
        ["SizeChart.Deleted"] = localizer => localizer["Cms.Audit.SizeChart.Deleted"],
        ["LengthGuide.Updated"] = localizer => localizer["Cms.Audit.LengthGuide.Updated"],
        ["ShopCategory.StatusChanged"] = localizer => localizer["Cms.Audit.ShopCategory.StatusChanged"],
        ["ShopCategory.Deleted"] = localizer => localizer["Cms.Audit.ShopCategory.Deleted"],
        ["ShopProduct.StatusChanged"] = localizer => localizer["Cms.Audit.ShopProduct.StatusChanged"],
        ["ShopProduct.Deleted"] = localizer => localizer["Cms.Audit.ShopProduct.Deleted"],
        ["ShopProductVariant.StockChanged"] = localizer => localizer["Cms.Audit.ShopProductVariant.StockChanged"],
        ["ShopProductVariant.Deleted"] = localizer => localizer["Cms.Audit.ShopProductVariant.Deleted"],
        ["StorePage.StatusChanged"] = localizer => localizer["Cms.Audit.StorePage.StatusChanged"],
        ["StorePage.Deleted"] = localizer => localizer["Cms.Audit.StorePage.Deleted"],
        ["ShippingMethod.Saved"] = localizer => localizer["Cms.Audit.ShippingMethod.Saved"],
        ["ShippingMethod.Deleted"] = localizer => localizer["Cms.Audit.ShippingMethod.Deleted"],
        ["ShopProduct.PriceChanged"] = localizer => localizer["Cms.Audit.ShopProduct.PriceChanged"],
        ["Discount.Saved"] = localizer => localizer["Cms.Audit.Discount.Saved"],
        ["Discount.Ended"] = localizer => localizer["Cms.Audit.Discount.Ended"],
        ["Discount.Deleted"] = localizer => localizer["Cms.Audit.Discount.Deleted"],
        ["Order.Placed"] = localizer => localizer["Cms.Audit.Order.Placed"],
        ["Order.RecipientChanged"] = localizer => localizer["Cms.Audit.Order.RecipientChanged"],
        ["Order.Returned"] = localizer => localizer["Cms.Audit.Order.Returned"],
        ["OrderReturn.Refunded"] = localizer => localizer["Cms.Audit.OrderReturn.Refunded"],
        ["OrderPayment.Reviewed"] = localizer => localizer["Cms.Audit.OrderPayment.Reviewed"],
        ["Order.StatusChanged"] = localizer => localizer["Cms.Audit.Order.StatusChanged"],
        ["Order.Paid"] = localizer => localizer["Cms.Audit.Order.Paid"],
        ["Order.RestPaid"] = localizer => localizer["Cms.Audit.Order.RestPaid"],
        ["Order.RestAsked"] = localizer => localizer["Cms.Audit.Order.RestAsked"],
        ["Order.Expired"] = localizer => localizer["Cms.Audit.Order.Expired"],
        ["Order.Cancelled"] = localizer => localizer["Cms.Audit.Order.Cancelled"],
        ["Order.TrackingCodeCorrected"] = localizer => localizer["Cms.Audit.Order.TrackingCodeCorrected"],
        ["OrderPayment.GivenUp"] = localizer => localizer["Cms.Audit.OrderPayment.GivenUp"],
        ["OrderPayment.RefundDue"] = localizer => localizer["Cms.Audit.OrderPayment.RefundDue"],
        ["StudioContent.StatusChanged"] = localizer => localizer["Cms.Audit.StudioContent.StatusChanged"],
        ["StudioContent.Deleted"] = localizer => localizer["Cms.Audit.StudioContent.Deleted"],
        ["StudioSettings.Updated"] = localizer => localizer["Cms.Audit.StudioSettings.Updated"],
        ["StudioRequest.StatusChanged"] = localizer => localizer["Cms.Audit.StudioRequest.StatusChanged"],
        ["StudioRequest.Assigned"] = localizer => localizer["Cms.Audit.StudioRequest.Assigned"],
        ["StudioRequest.Deleted"] = localizer => localizer["Cms.Audit.StudioRequest.Deleted"],
        ["ViewingLink.Created"] = localizer => localizer["Cms.Audit.ViewingLink.Created"],
        ["ViewingLink.Extended"] = localizer => localizer["Cms.Audit.ViewingLink.Extended"],
        ["ViewingLink.Revoked"] = localizer => localizer["Cms.Audit.ViewingLink.Revoked"],
        ["OrderPayment.Refunded"] = localizer => localizer["Cms.Audit.OrderPayment.Refunded"],
    };

    public static IReadOnlyCollection<string> All => Names.Keys;

    /// <returns>The action itself when it has no name, such as one that is no longer recorded.</returns>
    public static string For(IStringLocalizer<SharedResource> localizer, string action) =>
        Names.TryGetValue(action, out var name) ? name(localizer) : action;
}
