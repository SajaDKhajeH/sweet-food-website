using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Platform;

internal static class TenantStatusNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, TenantStatus status) => status switch
    {
        TenantStatus.PendingSetup => localizer["Cms.TenantStatus.PendingSetup"],
        TenantStatus.Active => localizer["Cms.TenantStatus.Active"],
        TenantStatus.Suspended => localizer["Cms.TenantStatus.Suspended"],
        TenantStatus.Archived => localizer["Cms.TenantStatus.Archived"],
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "A status without a name."),
    };

    public static StatusTone ToneOf(TenantStatus status) => status switch
    {
        TenantStatus.PendingSetup => StatusTone.Waiting,
        TenantStatus.Active => StatusTone.Done,
        TenantStatus.Suspended => StatusTone.Problem,
        _ => StatusTone.Off,
    };
}
