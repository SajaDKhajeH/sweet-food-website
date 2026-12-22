using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

internal static class CheckoutValidator
{
    /// <returns>Every problem, by the property that caused it; the recipient is complete only without any.</returns>
    public static (OrderRecipient Recipient, Dictionary<string, Error> Errors) Validate(CheckoutInput input)
    {
        var errors = new Dictionary<string, Error>();

        string Text(string? value, int maxLength, string field, bool isRequired = true)
        {
            var text = PersianText.Normalize(value);
            if (text.Length > maxLength)
            {
                errors[field] = ShopErrors.TextTooLong;
            }
            else if (isRequired && !CatalogFields.IsVisible(text))
            {
                errors[field] = ShopErrors.CheckoutFieldRequired;
            }

            return text;
        }

        var name = Text(input.FullName, CheckoutInput.NameMaxLength, nameof(input.FullName));
        if (!MobileNumber.TryNormalize(input.Mobile, out var mobile))
        {
            errors[nameof(input.Mobile)] = ShopErrors.CheckoutMobileInvalid;
        }

        var province = Text(input.Province, CheckoutInput.NameMaxLength, nameof(input.Province));
        var city = Text(input.City, CheckoutInput.NameMaxLength, nameof(input.City));
        var address = Text(input.Address, CheckoutInput.TextMaxLength, nameof(input.Address));

        // Often written in two groups of five.
        var postalCode = string.Concat(PersianText.Normalize(input.PostalCode).Where(c => c is not (' ' or '-')));
        if (postalCode.Length != CheckoutInput.PostalCodeLength || !postalCode.All(char.IsAsciiDigit))
        {
            errors[nameof(input.PostalCode)] = ShopErrors.CheckoutPostalCodeInvalid;
        }

        var note = Text(input.Note, CheckoutInput.TextMaxLength, nameof(input.Note), isRequired: false);
        if (!input.AcceptsTerms)
        {
            errors[nameof(input.AcceptsTerms)] = ShopErrors.CheckoutTermsRequired;
        }

        return (new OrderRecipient(name, mobile, province, city, address, postalCode, note.Length == 0 ? null : note), errors);
    }
}
