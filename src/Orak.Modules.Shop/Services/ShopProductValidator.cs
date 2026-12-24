using System.Text.RegularExpressions;
using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

internal static partial class ShopProductValidator
{
    public const int RialPerToman = 10;

    // Technical limits: a line total of the highest price and quantity still fits decimal(18,0).
    public const decimal MaxPriceToman = 1_000_000_000;
    private const int MaxWidthCm = 1000;
    private const int MaxSortOrder = 1_000_000;

    /// <summary>The name of a field of a variant in the details of an error.</summary>
    public static string VariantField(int index, string property) => $"{nameof(ShopProductInput.Variants)}-{index}-{property}";

    /// <param name="input">The form.</param>
    /// <param name="hasFabric">Whether the shop sells fabric; any other one sells by the piece and knows no width.</param>
    /// <returns>The values to store, or the first problem with its <see cref="ShopErrors.Field"/>.</returns>
    public static Result<ShopProductValues> Validate(ShopProductInput input, bool hasFabric = true)
    {
        // In the order of the form, so that the first problem is the one highest on the page.
        var fields = new CatalogFields();
        var name = fields.Name(input.Name, nameof(input.Name));
        if (input.CategoryId is null)
        {
            fields.Fail(ShopErrors.CategoryRequired, nameof(input.CategoryId));
        }

        fields.Status(input.Status, nameof(input.Status));
        var shortDescription = fields.Text(
            input.ShortDescription, ShopProductInput.TextMaxLength, nameof(input.ShortDescription));

        if (!Enum.IsDefined(input.SaleUnit) || (!hasFabric && input.SaleUnit != SaleUnit.Piece))
        {
            fields.Fail(ShopErrors.UnitInvalid, nameof(input.SaleUnit));
        }

        if (!PersianNumber.TryParse(input.PriceToman, out var price)
            || price is <= 0 or > MaxPriceToman
            || !decimal.IsInteger(price))
        {
            fields.Fail(ShopErrors.PriceInvalid, nameof(input.PriceToman));
        }

        var minQuantity = Quantity(input.MinQuantity, nameof(input.MinQuantity));
        var quantityStep = Quantity(input.QuantityStep, nameof(input.QuantityStep));
        decimal? lowStock = null;
        if (!string.IsNullOrWhiteSpace(input.LowStockQuantity))
        {
            if (SaleQuantity.TryParse(input.LowStockQuantity, out var limit))
            {
                lowStock = limit;
            }
            else
            {
                fields.Fail(ShopErrors.LowStockInvalid, nameof(input.LowStockQuantity));
            }
        }

        var variants = Variants(fields, input);

        if (input.ImageIds.Distinct().Count() > ShopProductInput.MaxImages)
        {
            fields.Fail(ShopErrors.TooManyImages, nameof(input.ImageIds));
        }

        var width = Whole(hasFabric ? input.WidthCm : null, 1, MaxWidthCm, ShopErrors.WidthInvalid, nameof(input.WidthCm));
        var values = new ShopProductValues(
            input.CategoryId.GetValueOrDefault(),
            name,
            fields.Slug(input.Slug, name, nameof(input.Slug)),
            shortDescription,
            fields.Html(input.DescriptionHtml, nameof(input.DescriptionHtml)),
            input.SaleUnit,
            price * RialPerToman,
            minQuantity,
            quantityStep,
            lowStock,
            width,
            fields.Text(input.Composition, ShopProductInput.TextMaxLength, nameof(input.Composition)),
            fields.Text(input.UsageText, ShopProductInput.TextMaxLength, nameof(input.UsageText)),
            fields.Text(input.CareText, ShopProductInput.TextMaxLength, nameof(input.CareText)),
            input.IsFeatured,
            input.Status,
            Whole(input.SortOrder, 0, MaxSortOrder, ShopErrors.SortOrderInvalid, nameof(input.SortOrder)) ?? 0,
            fields.Text(input.SeoTitle, ShopProductInput.NameMaxLength, nameof(input.SeoTitle)),
            fields.Text(input.SeoDescription, ShopProductInput.TextMaxLength, nameof(input.SeoDescription)),
            variants,
            [.. input.ImageIds.Distinct()]);
        return fields.Error is { } error ? Result.Failure<ShopProductValues>(error) : Result.Success(values);

        decimal Quantity(string? text, string field)
        {
            if (!SaleQuantity.TryParse(text, out var quantity) || quantity == 0)
            {
                fields.Fail(ShopErrors.QuantityInvalid, field);
            }
            else if (!FitsUnit(quantity, input.SaleUnit))
            {
                fields.Fail(ShopErrors.QuantityNotWhole, field);
            }

            return quantity;
        }

        int? Whole(string? text, int min, int max, Error problem, string field)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            if (PersianNumber.TryParse(text, out var number)
                && number >= min
                && number <= max
                && decimal.IsInteger(number))
            {
                return (int)number;
            }

            fields.Fail(problem, field);
            return null;
        }
    }

    private static List<ShopProductVariantValues> Variants(CatalogFields fields, ShopProductInput input)
    {
        var variants = new List<ShopProductVariantValues>();
        if (input.Variants.Count == 0)
        {
            fields.Fail(ShopErrors.VariantRequired, nameof(input.Variants));
        }
        else if (input.Variants.Count > ShopProductInput.MaxVariants)
        {
            fields.Fail(ShopErrors.TooManyVariants, nameof(input.Variants));
            return variants;
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < input.Variants.Count; i++)
        {
            var variant = input.Variants[i];
            var colorField = VariantField(i, nameof(variant.ColorName));
            var color = fields.Text(variant.ColorName, ShopProductInput.NameMaxLength, colorField);
            if (!CatalogFields.IsVisible(color) && (color is not null || input.Variants.Count > 1))
            {
                fields.Fail(ShopErrors.ColorNameRequired, colorField);
            }
            else if (color is not null && !names.Add(color))
            {
                fields.Fail(ShopErrors.ColorNameRepeated, colorField);
            }

            var hex = string.IsNullOrWhiteSpace(variant.ColorHex) ? null : variant.ColorHex.Trim().ToLowerInvariant();
            if (hex is not null && !HexColor().IsMatch(hex))
            {
                fields.Fail(ShopErrors.ColorInvalid, VariantField(i, nameof(variant.ColorHex)));
            }

            var stockField = VariantField(i, nameof(variant.Stock));
            if (!SaleQuantity.TryParse(variant.Stock, out var stock))
            {
                fields.Fail(ShopErrors.StockInvalid, stockField);
            }
            else if (!FitsUnit(stock, input.SaleUnit))
            {
                fields.Fail(ShopErrors.QuantityNotWhole, stockField);
            }

            variants.Add(new ShopProductVariantValues(
                variant.Id,
                color,
                hex,
                variant.ImageMediaId,
                variant.Id is null ? stock : stock - variant.StockSeen,
                variant.IsActive));
        }

        return variants;
    }

    private static bool FitsUnit(decimal quantity, SaleUnit unit) =>
        unit != SaleUnit.Piece || decimal.IsInteger(quantity);

    [GeneratedRegex(@"\A#[0-9a-f]{6}\z", RegexOptions.CultureInvariant)]
    private static partial Regex HexColor();
}
