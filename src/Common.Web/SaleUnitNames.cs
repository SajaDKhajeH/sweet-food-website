using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;

namespace Orak.Web.Common;

internal static class SaleUnitNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, SaleUnit unit) => unit switch
    {
        SaleUnit.Metre => localizer["Shop.Unit.Metre"],
        SaleUnit.Piece => localizer["Shop.Unit.Piece"],
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "A unit without a name."),
    };
}
