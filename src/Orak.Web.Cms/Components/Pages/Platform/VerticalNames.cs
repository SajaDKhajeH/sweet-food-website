using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Platform;

internal static class VerticalNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, Vertical vertical) => vertical switch
    {
        Vertical.Bakery => localizer["Cms.Vertical.Bakery"],
        Vertical.CookingTeacher => localizer["Cms.Vertical.CookingTeacher"],
        Vertical.Shop => localizer["Cms.Vertical.Shop"],
        Vertical.Studio => localizer["Cms.Vertical.Studio"],
        _ => throw new ArgumentOutOfRangeException(nameof(vertical), vertical, "A vertical without a name."),
    };
}
