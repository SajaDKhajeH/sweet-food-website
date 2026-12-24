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
        Vertical.FabricShop => localizer["Cms.Vertical.FabricShop"],
        Vertical.Studio => localizer["Cms.Vertical.Studio"],
        Vertical.ClothingShop => localizer["Cms.Vertical.ClothingShop"],
        Vertical.GeneralShop => localizer["Cms.Vertical.GeneralShop"],
        _ => throw new ArgumentOutOfRangeException(nameof(vertical), vertical, "A vertical without a name."),
    };
}
