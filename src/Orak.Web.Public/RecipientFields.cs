using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>The fields of an address, the same in the checkout and in the account.</summary>
internal static class RecipientFields
{
    public static IReadOnlyList<CheckoutField> For(
        IStringLocalizer<SharedResource> localizer, RecipientInput input, IReadOnlyDictionary<string, Error> errors)
    {
        string? Problem(string field) => errors.TryGetValue(field, out var error) ? localizer[error.MessageKey].Value : null;
        return
        [
            new(nameof(input.FullName), localizer["Public.Checkout.FullName"], input.FullName, Problem(nameof(input.FullName)), RecipientInput.NameMaxLength, "name"),
            new(nameof(input.Mobile), localizer["Public.Checkout.Mobile"], input.Mobile, Problem(nameof(input.Mobile)), 20, "tel", "tel", Hint: localizer["Public.Checkout.MobileHint"]),
            new(nameof(input.Province), localizer["Public.Checkout.Province"], input.Province, Problem(nameof(input.Province)), RecipientInput.NameMaxLength, "address-level1", Options: localizer["Public.Checkout.Provinces"].Value.Split('|')),
            new(nameof(input.City), localizer["Public.Checkout.City"], input.City, Problem(nameof(input.City)), RecipientInput.NameMaxLength, "address-level2"),
            new(nameof(input.Address), localizer["Public.Checkout.Address"], input.Address, Problem(nameof(input.Address)), RecipientInput.TextMaxLength, "street-address", Rows: 3, Hint: localizer["Public.Checkout.AddressHint"]),
            new(nameof(input.PostalCode), localizer["Public.Checkout.PostalCode"], input.PostalCode, Problem(nameof(input.PostalCode)), 20, "postal-code", "numeric", Hint: localizer["Public.Checkout.PostalCodeHint"]),
        ];
    }
}
