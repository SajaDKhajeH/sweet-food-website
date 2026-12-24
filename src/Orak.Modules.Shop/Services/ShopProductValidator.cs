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
    private const int MinModelHeightCm = 50;
    private const int MaxSortOrder = 1_000_000;

    /// <summary>The name of a field of a variant in the details of an error.</summary>
    public static string VariantField(int index, string property) => $"{nameof(ShopProductInput.Variants)}-{index}-{property}";

    /// <param name="input">The form.</param>
    /// <param name="hasFabric">Whether the shop sells fabric; any other one sells by the piece and knows no width.</param>
    /// <param name="hasSizes">Whether the shop sells clothing; any other one knows neither sizes nor what belongs to them.</param>
    /// <returns>The values to store, or the first problem with its <see cref="ShopErrors.Field"/>.</returns>
    public static Result<ShopProductValues> Validate(ShopProductInput input, bool hasFabric = true, bool hasSizes = false)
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

        var variants = Variants(fields, input, hasSizes);

        if (input.ImageIds.Distinct().Count() > ShopProductInput.MaxImages)
        {
            fields.Fail(ShopErrors.TooManyImages, nameof(input.ImageIds));
        }

        var garment = hasSizes ? Garment() : GarmentValues.None;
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
            [.. input.ImageIds.Distinct()],
            garment);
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

        GarmentValues Garment()
        {
            Known(input.Fit, nameof(input.Fit));
            Known(input.Stretch, nameof(input.Stretch));
            Known(input.Sheerness, nameof(input.Sheerness));

            // They are kept while nothing is sewn to measure, but only what is offered has to be complete.
            var isMadeToMeasure = variants.Exists(v => v.SizeName == SizeNames.MadeToMeasure);
            var asked = input.AskedMeasures.Where(MeasureValues.Known.Contains).Aggregate(BodyMeasure.None, (all, m) => all | m);
            if (isMadeToMeasure && asked == BodyMeasure.None)
            {
                fields.Fail(ShopErrors.AskedMeasuresRequired, nameof(input.AskedMeasures));
            }

            if (isMadeToMeasure && string.IsNullOrWhiteSpace(input.PreparationDays))
            {
                fields.Fail(ShopErrors.PreparationDaysInvalid, nameof(input.PreparationDays));
            }

            // Together they are still a price.
            decimal? extra = null;
            if (!string.IsNullOrWhiteSpace(input.SewingExtraToman))
            {
                if (PersianNumber.TryParse(input.SewingExtraToman, out var typed)
                    && typed >= 0 && typed + price <= MaxPriceToman && decimal.IsInteger(typed))
                {
                    extra = typed == 0 ? null : typed * RialPerToman;
                }
                else
                {
                    fields.Fail(ShopErrors.SewingExtraInvalid, nameof(input.SewingExtraToman));
                }
            }

            var matches = input.MatchIds.Distinct().ToList();
            if (matches.Count > ShopProductInput.MaxMatches)
            {
                fields.Fail(ShopErrors.TooManyMatches, nameof(input.MatchIds));
            }

            return new GarmentValues(
                input.SizeChartId,
                input.Fit,
                input.Stretch,
                input.Sheerness,
                Whole(input.ModelHeightCm, MinModelHeightCm, (int)MeasureValues.Max, ShopErrors.ModelHeightInvalid, nameof(input.ModelHeightCm)),
                fields.Text(input.ModelSize, SizeNames.MaxLength, nameof(input.ModelSize)),
                asked,
                Whole(input.PreparationDays, 1, ShopProductInput.MaxPreparationDays, ShopErrors.PreparationDaysInvalid, nameof(input.PreparationDays)),
                extra,
                matches);
        }

        void Known<T>(T? choice, string field)
            where T : struct, Enum
        {
            if (choice is { } value && !Enum.IsDefined(value))
            {
                fields.Fail(ShopErrors.GarmentChoiceInvalid, field);
            }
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

    private static List<ShopProductVariantValues> Variants(CatalogFields fields, ShopProductInput input, bool hasSizes)
    {
        var variants = new List<ShopProductVariantValues>();
        if (input.Variants.Count == 0)
        {
            fields.Fail(ShopErrors.VariantRequired, nameof(input.Variants));
        }
        else if (input.Variants.Count > (hasSizes ? ShopProductInput.MaxGarmentVariants : ShopProductInput.MaxVariants))
        {
            fields.Fail(hasSizes ? ShopErrors.TooManySizes : ShopErrors.TooManyVariants, nameof(input.Variants));
            return variants;
        }

        // One colour or several sizes need no name of a colour, one size or several colours no name of a size.
        var needsSize = hasSizes && input.Variants.Exists(v => !string.IsNullOrWhiteSpace(v.SizeName));
        var needsColor = needsSize ? input.Variants.Exists(v => !string.IsNullOrWhiteSpace(v.ColorName)) : input.Variants.Count > 1;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // What is wrong with a colour is said once, and not for each of its sizes.
        var told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < input.Variants.Count; i++)
        {
            var variant = input.Variants[i];
            var colorField = VariantField(i, nameof(variant.ColorName));
            var color = fields.Text(variant.ColorName, ShopProductInput.NameMaxLength, colorField);
            if (!CatalogFields.IsVisible(color) && (color is not null || needsColor))
            {
                if (told.Add(string.Empty))
                {
                    fields.Fail(ShopErrors.ColorNameRequired, colorField);
                }
            }
            else if (color is not null && !needsSize && !names.Add(color))
            {
                fields.Fail(ShopErrors.ColorNameRepeated, colorField);
            }

            string? size = null;
            if (needsSize)
            {
                var sizeField = VariantField(i, nameof(variant.SizeName));
                size = SizeNames.Normalize(variant.SizeName);
                if (size != SizeNames.MadeToMeasure && !SizeNames.IsValid(size))
                {
                    fields.Fail(ShopErrors.SizeNameInvalid, sizeField);
                }
                else if (!names.Add($"{color}\n{size}"))
                {
                    if (color is null)
                    {
                        fields.Fail(ShopErrors.SizeNameRepeated, sizeField);
                    }
                    else if (told.Add(color))
                    {
                        // In a table of colours and sizes that is a colour that stands there twice.
                        fields.Fail(ShopErrors.ColorNameRepeated, colorField);
                    }
                }
            }

            var hex = string.IsNullOrWhiteSpace(variant.ColorHex) ? null : variant.ColorHex.Trim().ToLowerInvariant();
            if (hex is not null && !HexColor().IsMatch(hex))
            {
                fields.Fail(ShopErrors.ColorInvalid, VariantField(i, nameof(variant.ColorHex)));
            }

            var stockField = VariantField(i, nameof(variant.Stock));
            if (!SaleQuantity.TryParse(variant.Stock, out var stock))
            {
                fields.Fail(input.SaleUnit == SaleUnit.Piece ? ShopErrors.PiecesInvalid : ShopErrors.StockInvalid, stockField);
            }
            else if (!FitsUnit(stock, input.SaleUnit))
            {
                fields.Fail(ShopErrors.QuantityNotWhole, stockField);
            }

            variants.Add(new ShopProductVariantValues(
                variant.Id,
                color,
                size,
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
