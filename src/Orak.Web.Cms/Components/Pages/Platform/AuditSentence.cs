using Microsoft.Extensions.Localization;
using Orak.Modules.Platform.Services;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Modules.Studio.Domain;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Pages.Shop;
using Orak.Web.Cms.Components.Pages.Studio;
using Orak.Web.Cms.Export;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Platform;

/// <summary>An entry of the audit log in words. Older entries say less about what they concern.</summary>
internal static class AuditSentence
{
    private const string From = "from";
    private const string To = "to";
    private const string Status = "status";

    // What the sentence itself says.
    private static readonly string[] Told = ["name", "code", From, To, Status];

    /// <returns>For example "Stock changed: "Linen", from 0 to 54", in Persian.</returns>
    public static string For(IStringLocalizer<SharedResource> localizer, AuditItem entry)
    {
        var details = entry.Details;
        var sentence = AuditActionNames.For(localizer, entry.Action);
        if (details.GetValueOrDefault("name") is { } name)
        {
            sentence = localizer["Cms.Audit.OfThing", sentence, Name(localizer, entry.Action, name)];
        }
        else if (details.GetValueOrDefault("code") is { } code)
        {
            // Read out at the counter as it is printed, so with Latin digits.
            sentence = localizer["Cms.Audit.OfThing", sentence, code];
        }

        // A dash is what a new thing was before.
        var (before, after) = (details.GetValueOrDefault(From), details.GetValueOrDefault(To) ?? details.GetValueOrDefault(Status));
        return (before, after) switch
        {
            (_, null) => sentence,
            (null or "-" or "", _) => localizer["Cms.Audit.To", sentence, Value(localizer, entry.Action, after)],
            _ => localizer["Cms.Audit.FromTo", sentence, Value(localizer, entry.Action, before), Value(localizer, entry.Action, after)],
        };
    }

    /// <returns>What <see cref="For"/> leaves out, with a label.</returns>
    public static IEnumerable<(string Label, string Value)> Rest(IStringLocalizer<SharedResource> localizer, AuditItem entry) =>
        entry.Details.Where(d => !Told.Contains(d.Key)).Select(d => (Label(localizer, d.Key), Value(localizer, entry.Action, d.Value)));

    private static string Label(IStringLocalizer<SharedResource> localizer, string key) => key switch
    {
        "reason" => localizer["Cms.Audit.Reason"],
        "role" => localizer["Cms.Audit.Role"],
        "fields" => localizer["Cms.Audit.Fields"],
        "slug" => localizer["Cms.TenantNew.Slug"],
        "vertical" => localizer["Cms.Tenants.Vertical"],
        "keptRial" => localizer["Cms.Audit.KeptRial"],
        "wasPaid" => localizer["Cms.Audit.WasPaid"],
        "priceRial" => localizer["Cms.Audit.PriceRial"],
        "freeFromRial" => localizer["Cms.Audit.FreeFromRial"],
        "file" => localizer["Cms.Audit.File"],
        "rows" => localizer["Cms.Audit.Rows"],
        "fromRial" => localizer["Cms.Audit.FromRial"],
        "toRial" => localizer["Cms.Audit.ToRial"],
        "amountRial" => localizer["Cms.Audit.AmountRial"],
        "source" => localizer["Cms.Audit.Source"],
        "method" => localizer["Cms.Order.PaymentMethod"],
        "mobileChanged" => localizer["Cms.Audit.MobileChanged"],
        "active" => localizer["Cms.Shipping.Active"],
        "link" => localizer["Cms.Audit.Link"],
        "hostname" => localizer["Cms.Audit.Hostname"],
        "notified" => localizer["Cms.Audit.Notified"],
        "stage" => localizer["Cms.Sewing.Stage"],
        "rating" => localizer["Cms.Audit.Rating"],
        "onlineOrdering" => localizer["Cms.ShopSettings.Ordering"],
        _ => key,
    };

    private static string Value(IStringLocalizer<SharedResource> localizer, string action, string value) => value switch
    {
        "True" => localizer["Cms.Audit.Yes"],
        "False" => localizer["Cms.Audit.No"],
        Roles.TenantOwner => localizer["Cms.Tenant.Owner"],
        Roles.TenantEditor => localizer["Cms.Users.Editor"],
        Roles.SuperAdmin => localizer["Cms.Users.SuperAdmin"],
        _ when action == "Order.Placed" && Enum.TryParse<OrderSource>(value, out var source) && Enum.IsDefined(source) =>
            OrderTexts.For(localizer, source),
        _ when action is "Order.Paid" or "Order.RestPaid" && Enum.TryParse<ManualPaymentMethod>(value, out var method) && Enum.IsDefined(method) =>
            OrderTexts.For(localizer, method),
        _ when action.StartsWith("Order.", StringComparison.Ordinal) && Enum.TryParse<OrderStatus>(value, out var order) && Enum.IsDefined(order) =>
            OrderStatusNames.For(localizer, order),
        _ when action.StartsWith("SewingStep.", StringComparison.Ordinal) && Enum.TryParse<SewingStage>(value, out var stage) && Enum.IsDefined(stage) =>
            SewingTexts.For(localizer, stage),
        _ when action.StartsWith("ProductReview.", StringComparison.Ordinal) && int.TryParse(value, out _) => FaDigits.ToPersian(value),
        _ when action.StartsWith("ProductReview.", StringComparison.Ordinal) && Enum.TryParse<ReviewRejectReason>(value, out var reason)
            && Enum.IsDefined(reason) => ReviewTexts.For(localizer, reason),
        _ when action == "StudioRequest.StatusChanged" && Enum.TryParse<StudioRequestStatus>(value, out var request) && Enum.IsDefined(request) =>
            StudioTexts.For(localizer, request),
        _ when action.EndsWith(".StatusChanged", StringComparison.Ordinal) && Enum.TryParse<PublishStatus>(value, out var publish)
            && Enum.IsDefined(publish) => PublishStatusNames.For(localizer, publish),
        // The name of the only kind of shop before ADR-0024.
        "Shop" when action == "Tenant.Created" => VerticalNames.For(localizer, Vertical.FabricShop),
        _ when action == "Tenant.Created" && Enum.TryParse<Vertical>(value, out var vertical) && Enum.IsDefined(vertical) =>
            VerticalNames.For(localizer, vertical),
        _ when action == "Export.Downloaded" => FileName(localizer, value),
        _ when action == "ShopProductVariant.StockChanged" && PersianNumber.TryParse(value, out var number) => PersianNumber.Format(number),
        _ => value,
    };

    // Goods are recorded with their colour and size, and one that is sewn to measure has a sign for a size.
    private static string Name(IStringLocalizer<SharedResource> localizer, string action, string name) =>
        action.StartsWith("ShopProductVariant.", StringComparison.Ordinal) && name.EndsWith($" {SizeNames.MadeToMeasure}", StringComparison.Ordinal)
            ? $"{FaDigits.ToPersian(name[..^1])}{localizer["Shop.Size.MadeToMeasure"]}"
            : FaDigits.ToPersian(name);

    private static string FileName(IStringLocalizer<SharedResource> localizer, string file) => file switch
    {
        ExportFile.Orders => localizer["Cms.Orders.Title"],
        ExportFile.Products => localizer["Cms.Products.Title"],
        ExportFile.Sales => localizer["Cms.Reports.Sales"],
        ExportFile.Payments => localizer["Cms.Reports.Payments"],
        ExportFile.Stock => localizer["Cms.Reports.Stock"],
        ExportFile.BestSellers => localizer["Cms.Reports.BestSellers"],
        ExportFile.StockTurn => localizer["Cms.Reports.StockTurn"],
        ExportFile.Unfinished => localizer["Cms.Reports.Unfinished"],
        ExportFile.Places => localizer["Cms.Reports.Places"],
        ExportFile.Speed => localizer["Cms.Reports.Speed"],
        ExportFile.Buyers => localizer["Cms.Reports.Buyers"],
        ExportFile.BuyerList => localizer["Cms.Buyers.Title"],

        // The number of rows.
        _ => FaDigits.ToPersian(file),
    };
}
