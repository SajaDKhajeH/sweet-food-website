using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

internal static class ShopCategoryValidator
{
    /// <returns>The values to store, or the first problem with its <see cref="ShopErrors.Field"/>.</returns>
    public static Result<ShopCategoryValues> Validate(ShopCategoryInput input)
    {
        var fields = new CatalogFields();
        var name = fields.Name(input.Name, nameof(input.Name));
        var slug = fields.Slug(input.Slug, name, nameof(input.Slug));
        var description = fields.Html(input.DescriptionHtml, nameof(input.DescriptionHtml));
        fields.Status(input.Status, nameof(input.Status));

        var values = new ShopCategoryValues(
            name,
            slug,
            description,
            input.ImageMediaId,
            input.Status,
            fields.Text(input.SeoTitle, ShopCategoryInput.NameMaxLength, nameof(input.SeoTitle)),
            fields.Text(input.SeoDescription, ShopCategoryInput.TextMaxLength, nameof(input.SeoDescription)));
        return fields.Error is { } error ? Result.Failure<ShopCategoryValues>(error) : Result.Success(values);
    }
}
