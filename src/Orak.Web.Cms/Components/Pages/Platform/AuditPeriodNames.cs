using Microsoft.Extensions.Localization;
using Orak.Modules.Platform.Services;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Platform;

internal static class AuditPeriodNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, AuditPeriod period) => period switch
    {
        AuditPeriod.Today => localizer["Cms.Orders.Today"],
        AuditPeriod.Week => localizer["Cms.Orders.Week"],
        AuditPeriod.Month => localizer["Cms.Orders.Month"],
        _ => localizer["Cms.List.All"],
    };
}
