using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

internal static class CheckoutValidator
{
    /// <param name="input">The form.</param>
    /// <param name="recipient">Where to send it: the form itself or a saved address.</param>
    /// <returns>Every problem, by the property that caused it; the recipient is complete only without any.</returns>
    public static (OrderRecipient Recipient, Dictionary<string, Error> Errors) Validate(CheckoutInput input, RecipientInput recipient)
    {
        var (values, errors) = Validate(recipient);
        var note = Text(input.Note, RecipientInput.TextMaxLength, nameof(input.Note), errors, isRequired: false);
        if (!input.AcceptsTerms)
        {
            errors[nameof(input.AcceptsTerms)] = ShopErrors.CheckoutTermsRequired;
        }

        return (values with { Note = note.Length == 0 ? null : note }, errors);
    }

    /// <returns>As the other one; without a note.</returns>
    public static (OrderRecipient Recipient, Dictionary<string, Error> Errors) Validate(RecipientInput input)
    {
        var errors = new Dictionary<string, Error>();
        var name = Text(input.FullName, RecipientInput.NameMaxLength, nameof(input.FullName), errors);
        if (!MobileNumber.TryNormalize(input.Mobile, out var mobile))
        {
            errors[nameof(input.Mobile)] = ShopErrors.CheckoutMobileInvalid;
        }

        var province = Text(input.Province, RecipientInput.NameMaxLength, nameof(input.Province), errors);
        var city = Text(input.City, RecipientInput.NameMaxLength, nameof(input.City), errors);
        var address = Text(input.Address, RecipientInput.TextMaxLength, nameof(input.Address), errors);

        // Often written in two groups of five.
        var postalCode = string.Concat(PersianText.Normalize(input.PostalCode).Where(c => c is not (' ' or '-')));
        if (postalCode.Length != RecipientInput.PostalCodeLength || !postalCode.All(char.IsAsciiDigit))
        {
            errors[nameof(input.PostalCode)] = ShopErrors.CheckoutPostalCodeInvalid;
        }

        return (new OrderRecipient(name, mobile, province, city, address, postalCode, Note: null), errors);
    }

    /// <returns>All of them as one, for a form of the CMS.</returns>
    public static Error Join(IReadOnlyDictionary<string, Error> errors)
    {
        var all = errors.Select(e => e.Value.For(e.Key)).ToList();
        return all[0] with { Others = [.. all.Skip(1)] };
    }

    private static string Text(
        string? value, int maxLength, string field, Dictionary<string, Error> errors, bool isRequired = true)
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
}
