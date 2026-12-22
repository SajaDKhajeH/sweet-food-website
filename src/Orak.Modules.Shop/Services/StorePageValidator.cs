using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

internal static class StorePageValidator
{
    /// <summary>How the starter pages mark what the owner has to write: <c>[[opening hours]]</c>.</summary>
    public const string Placeholder = "[[";

    /// <returns>The values to store, or the first problem with its <see cref="ShopErrors.Field"/>.</returns>
    public static Result<StorePageValues> Validate(StorePageInput input)
    {
        var fields = new CatalogFields();
        var title = fields.Name(input.Title, nameof(input.Title));
        var slug = fields.Slug(input.Slug, title, nameof(input.Slug));
        var body = fields.Html(input.BodyHtml, nameof(input.BodyHtml));
        fields.Status(input.Status, nameof(input.Status));

        if (input.Status == PublishStatus.Published)
        {
            if (body is null)
            {
                fields.Fail(ShopErrors.PageEmpty, nameof(input.BodyHtml));
            }
            else if (body.Contains(Placeholder, StringComparison.Ordinal))
            {
                fields.Fail(ShopErrors.PageHasPlaceholder, nameof(input.BodyHtml));
            }
        }

        var values = new StorePageValues(
            title,
            slug,
            body,
            input.ShowInFooter,
            input.Status,
            fields.Text(input.SeoTitle, StorePageInput.TitleMaxLength, nameof(input.SeoTitle)),
            fields.Text(input.SeoDescription, StorePageInput.TextMaxLength, nameof(input.SeoDescription)));
        return fields.Error is { } error ? Result.Failure<StorePageValues>(error) : Result.Success(values);
    }
}
