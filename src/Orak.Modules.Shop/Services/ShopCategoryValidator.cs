using System.Text;
using Orak.Modules.Content.Services;
using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

internal static class ShopCategoryValidator
{
    /// <returns>The values to store, or the first problem with its <see cref="ShopErrors.Field"/>.</returns>
    public static Result<ShopCategoryValues> Validate(ShopCategoryInput input)
    {
        Error? error = null;

        var name = Text(input.Name, ShopCategoryInput.NameMaxLength, nameof(input.Name));

        // Joiners and direction marks survive trimming but display as nothing.
        if (name is null || !name.EnumerateRunes().Any(Rune.IsLetterOrDigit))
        {
            Fail(ShopErrors.NameRequired, nameof(input.Name));
        }

        var slug = Slug.Normalize(string.IsNullOrWhiteSpace(input.Slug) ? name : input.Slug);
        if (slug.Length == 0)
        {
            Fail(ShopErrors.SlugInvalid, nameof(input.Slug));
        }

        string? description = null;
        if (input.DescriptionHtml?.Length > RichText.MaxLength)
        {
            Fail(ShopErrors.TextTooLong, nameof(input.DescriptionHtml));
        }
        else
        {
            description = RichText.Sanitize(input.DescriptionHtml);
        }

        if (!Enum.IsDefined(input.Status))
        {
            Fail(ShopErrors.StatusInvalid, nameof(input.Status));
        }

        var values = new ShopCategoryValues(
            name ?? string.Empty,
            slug,
            description,
            input.ImageMediaId,
            input.Status,
            Text(input.SeoTitle, ShopCategoryInput.NameMaxLength, nameof(input.SeoTitle)),
            Text(input.SeoDescription, ShopCategoryInput.TextMaxLength, nameof(input.SeoDescription)));
        return error is null ? Result.Success(values) : Result.Failure<ShopCategoryValues>(error);

        void Fail(Error problem, string field) => error ??= problem.For(field);

        string? Text(string? value, int maxLength, string field)
        {
            var text = PersianText.Normalize(value);
            if (text.Length > maxLength)
            {
                Fail(ShopErrors.TextTooLong, field);
            }

            return text.Length == 0 ? null : text;
        }
    }
}
