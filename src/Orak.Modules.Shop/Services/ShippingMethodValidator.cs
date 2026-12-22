using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

internal static class ShippingMethodValidator
{
    /// <returns>The values to store, or the first problem with its <see cref="ShopErrors.Field"/>.</returns>
    public static Result<ShippingMethodValues> Validate(ShippingMethodInput input)
    {
        var fields = new CatalogFields();
        var name = fields.Name(input.Name, nameof(input.Name));
        var price = 0m;
        if (!input.IsPaidToCarrier
            && (!PersianNumber.TryParse(input.PriceToman, out price)
                || price > ShopProductValidator.MaxPriceToman
                || !decimal.IsInteger(price)))
        {
            fields.Fail(ShopErrors.ShippingPriceInvalid, nameof(input.PriceToman));
        }

        var values = new ShippingMethodValues(
            name,
            fields.Text(input.Description, ShippingMethodInput.TextMaxLength, nameof(input.Description)),
            price * ShopProductValidator.RialPerToman,
            input.IsPaidToCarrier,
            input.IsActive);
        return fields.Error is { } error ? Result.Failure<ShippingMethodValues>(error) : Result.Success(values);
    }
}
