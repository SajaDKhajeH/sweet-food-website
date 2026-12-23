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

    /// <returns>What is wrong with the typed quantity and what to do instead, or null.</returns>
    public static string? Problem(IStringLocalizer<SharedResource> localizer, QuantityField field) =>
        !SaleQuantity.TryParse(field.Value, out var quantity) ? Unreadable(localizer, field)
        : SaleQuantity.Check(quantity, field.Min, field.Step, field.Available) switch
        {
            SaleQuantityProblem.None => null,
            SaleQuantityProblem.OffStep => OffStep(
                localizer,
                field.Unit,
                PersianNumber.Format(quantity),
                SaleQuantity.Nearest(quantity, field.Min, field.Step, field.Available) switch
                {
                    ({ } smaller, { } larger) => Either(localizer, PersianNumber.Format(smaller), PersianNumber.Format(larger)),
                    var (smaller, larger) => PersianNumber.Format((smaller ?? larger)!.Value),
                }),
            _ => NotEnough(localizer, field),
        };

    public static string Unreadable(IStringLocalizer<SharedResource> localizer, QuantityField field) =>
        localizer["Public.Cart.Unreadable", PersianNumber.Format(field.Min)];

    public static string NotEnough(IStringLocalizer<SharedResource> localizer, QuantityField field) => field.Available == 0
        ? localizer["Shop.Stock.SoldOut"]
        : localizer["Public.Cart.NotEnough", PersianNumber.Format(field.Available), SaleUnitNames.For(localizer, field.Unit)];

    /// <summary>For whoever has chosen the largest quantity, and wonders why there is no more.</summary>
    public static string All(IStringLocalizer<SharedResource> localizer, QuantityField field) =>
        localizer["Public.Cart.All", PersianNumber.Format(field.Available), SaleUnitNames.For(localizer, field.Unit)];

    /// <param name="localizer">The strings.</param>
    /// <param name="unit">Of both quantities.</param>
    /// <param name="quantity">What cannot be bought.</param>
    /// <param name="instead">What can.</param>
    public static string OffStep(IStringLocalizer<SharedResource> localizer, SaleUnit unit, string quantity, string instead) =>
        localizer["Public.Cart.OffStep", quantity, SaleUnitNames.For(localizer, unit), instead];

    public static string Either(IStringLocalizer<SharedResource> localizer, string smaller, string larger) =>
        localizer["Public.Cart.Either", smaller, larger];
}
