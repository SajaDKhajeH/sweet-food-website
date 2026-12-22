using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>What a buyer reads about a quantity.</summary>
internal static class QuantityText
{
    public static string Rule(IStringLocalizer<SharedResource> localizer, decimal min, decimal step, SaleUnit unit) =>
        localizer["Public.Product.Quantity", PersianNumber.Format(min), PersianNumber.Format(step), SaleUnitNames.For(localizer, unit)];

    /// <returns>Null when there is no problem.</returns>
    public static string? For(
        IStringLocalizer<SharedResource> localizer,
        SaleQuantityProblem problem,
        decimal min,
        decimal step,
        decimal available,
        SaleUnit unit) => problem switch
        {
            SaleQuantityProblem.None => null,
            SaleQuantityProblem.SoldOut => localizer["Shop.Stock.SoldOut"],
            SaleQuantityProblem.NotEnough => localizer["Public.Cart.NotEnough", PersianNumber.Format(available), SaleUnitNames.For(localizer, unit)],
            _ => Rule(localizer, min, step, unit),
        };
}
