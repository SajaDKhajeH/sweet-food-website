using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.UnitTests;

/// <summary>Sizes and measures of a shop for clothing (SHOP.md §12).</summary>
public sealed class GarmentTests
{
    [Fact]
    [Trait("Feature", "F-SHP-50")]
    public void SizeNames_AreWrittenInOneWay()
    {
        foreach (var (typed, stored) in new[] { ("\u06F3\u06F8", "38"), ("\u0663\u0668", "38"), (" xl ", "XL"), ("2xl", "2XL"), ("38 / 40", "38 / 40"), (null, string.Empty), ("  ", string.Empty) })
        {
            SizeNames.Normalize(typed).ShouldBe(stored);
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-50")]
    public void SizeNames_AreSortedAsPeopleCountThem()
    {
        string[] wanted = ["36", "38", "38/40", "40", "100", "XXS", "XS", "S", "M", "L", "XL", "2XL", "3XL", "XXXXL", "ONE SIZE", SizeNames.MadeToMeasure];

        SizeNames.Sort(wanted.Reverse()).ShouldBe(wanted);
        SizeNames.Sort(wanted.Order(StringComparer.Ordinal)).ShouldBe(wanted);
        foreach (var series in SizeNames.Series)
        {
            SizeNames.Sort(series.Reverse()).ShouldBe(series);
        }
    }

    [Theory]
    [Trait("Feature", "F-SHP-50")]
    [InlineData(null)]
    [InlineData(" , ")]
    [InlineData("38,40", "38", "40")]
    [InlineData("\u06F3\u06F8\u060C \u06F4\u06F0 xl", "38", "40", "XL")]
    [InlineData("38 \u00A0 40\t42", "38", "40", "42")]
    [InlineData("free size , \u0641\u0631\u06CC \u0633\u0627\u06CC\u0632", "FREE", "SIZE", "\u0641\u0631\u06CC \u0633\u0627\u06CC\u0632")]
    public void Sizes_AreReadSeveralAtOnce(string? typed, params string[] sizes) => SizeNames.Split(typed).ShouldBe(sizes);

    [Fact]
    [Trait("Feature", "F-SHP-52")]
    public void Measures_AreStoredAsAShortTextAndReadBack()
    {
        var values = MeasureValues.Of(new Dictionary<BodyMeasure, decimal> { [BodyMeasure.Waist] = 70, [BodyMeasure.Bust] = 92.5m, [BodyMeasure.Height] = 168 });

        var text = values.ToString();

        text.Length.ShouldBeLessThan(MeasureValues.MaxLength);
        var read = MeasureValues.Parse(text);
        read.Items.ShouldBe(values.Items);
        read.Items.Select(v => v.Key).ShouldBe([BodyMeasure.Height, BodyMeasure.Bust, BodyMeasure.Waist]);
        read[BodyMeasure.Hip].ShouldBeNull();

        // All of them, as large as they can be, still fit into the column.
        MeasureValues.Of(MeasureValues.Known.ToDictionary(m => m, _ => 249.5m)).ToString().Length.ShouldBeLessThanOrEqualTo(MeasureValues.MaxLength);
    }

    [Theory]
    [Trait("Feature", "F-SHP-52")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("x")]
    [InlineData("0:90;3:90;-1:5;999:5;1:-5;1:1e3;2:;:7;;")]
    public void Measures_ThatCannotBeRead_AreLeftOut(string? text) => MeasureValues.Parse(text).Items.ShouldBeEmpty();

    [Fact]
    [Trait("Feature", "F-SHP-50")]
    public void Garment_HasEachSizeOfAColourOnce()
    {
        var input = Input(Variant("Red", "\u06F3\u06F8"), Variant("Red", "40"), Variant("Blue", "38"));
        var values = Validate(input);
        values.Variants.Select(v => (v.ColorName, v.SizeName)).ShouldBe([("Red", "38"), ("Red", "40"), ("Blue", "38")]);

        CodeOf(Input(Variant("Red", "l"), Variant("Red", "L"))).ShouldNotBeNull();
        CodeOf(Input(Variant(null, "38"), Variant(null, "38"))).ShouldBe("shop.size.name_repeated");
        CodeOf(Input(Variant("Red", "38"), Variant("Red", null))).ShouldBe("shop.size.name_invalid");
        CodeOf(Input(Variant("Red", "38"), Variant(null, "38"))).ShouldBe("shop.product.color_name_required");
        CodeOf(Input(Variant("Red", new string('8', SizeNames.MaxLength + 1)))).ShouldBe("shop.size.name_invalid");

        // One colour needs no name, and what has no sizes is like in any other shop.
        CodeOf(Input(Variant(null, "38"), Variant(null, "40"))).ShouldBeNull();
        CodeOf(Input(Variant("Red", null), Variant("Blue", null))).ShouldBeNull();
        CodeOf(Input(Variant("Red", null), Variant("Red", null))).ShouldBe("shop.product.color_name_repeated");

        var many = Enumerable.Range(1, ShopProductInput.MaxGarmentVariants).Select(i => Variant("Red", $"{i}")).ToArray();
        CodeOf(Input(many)).ShouldBeNull();
        CodeOf(Input([.. many, Variant("Red", "999")])).ShouldBe("shop.garment.too_many_sizes");
    }

    [Theory]
    [Trait("Feature", "F-SHP-52")]
    [InlineData("*")]
    [InlineData(" *")]
    public void SewnToMeasure_NeedsWhatIsAskedAndHowLongItTakes(string size)
    {
        var input = Input(Variant("Red", size));
        CodeOf(input).ShouldBe("shop.garment.asked_measures_required");

        input.AskedMeasures = [BodyMeasure.Hip, BodyMeasure.Bust, (BodyMeasure)4096];
        CodeOf(input).ShouldBe("shop.garment.preparation_days_invalid");
        foreach (var wrong in new[] { "0", "91", "1.5", "x" })
        {
            input.PreparationDays = wrong;
            CodeOf(input).ShouldBe("shop.garment.preparation_days_invalid", wrong);
        }

        input.PreparationDays = "\u06F1\u06F0";
        var values = Validate(input);
        (values.Garment.AskedMeasures, values.Garment.PreparationDays).ShouldBe((BodyMeasure.Bust | BodyMeasure.Hip, 10));
        values.Variants.Single().SizeName.ShouldBe(SizeNames.MadeToMeasure);
    }

    [Fact]
    [Trait("Feature", "F-SHP-50")]
    public void WhatBelongsToClothes_IsUnknownInOtherShops()
    {
        var input = Input(Variant("Red", "38"));
        (input.Fit, input.ModelHeightCm, input.ModelSize, input.MatchIds, input.SizeChartId) =
            (GarmentFit.Loose, "172", "38", [Guid.CreateVersion7()], Guid.CreateVersion7());

        var values = ShopProductValidator.Validate(input, hasFabric: false).Value;

        values.Garment.ShouldBe(GarmentValues.None);
        values.Variants.Single().SizeName.ShouldBeNull();
        var garment = Validate(input).Garment;
        (garment.Fit, garment.ModelHeightCm, garment.ModelSize, garment.MatchIds.Count).ShouldBe((GarmentFit.Loose, 172, "38", 1));

        input.ModelHeightCm = "17";
        CodeOf(input).ShouldBe("shop.garment.model_height_invalid");
        (input.ModelHeightCm, input.Fit) = (null, (GarmentFit)99);
        CodeOf(input).ShouldBe("shop.garment.choice_invalid");
        (input.Fit, input.MatchIds) = (null, [.. Enumerable.Range(0, ShopProductInput.MaxMatches + 1).Select(_ => Guid.CreateVersion7())]);
        CodeOf(input).ShouldBe("shop.garment.too_many_matches");
    }

    [Theory]
    [Trait("Feature", "F-SHP-54")]
    [InlineData(null, null)]
    [InlineData("0", null)]
    [InlineData("\u06F4\u06F0\u06F0\u06F0\u06F0", 400_000)]
    public void SewingExtra_IsKeptInRial(string? typed, int? stored)
    {
        var input = Input(Variant("Red", "38"));
        input.SewingExtraToman = typed;

        Validate(input).Garment.SewingExtraRial.ShouldBe(stored);

        foreach (var wrong in new[] { "-1", "1.5", "x", "99999999999" })
        {
            input.SewingExtraToman = wrong;
            CodeOf(input).ShouldBe("shop.garment.sewing_extra_invalid", wrong);
        }
    }

    private static ShopProductVariantInput Variant(string? color, string? size) => new() { ColorName = color, SizeName = size, Stock = "3" };

    private static ShopProductInput Input(params ShopProductVariantInput[] variants) => new()
    {
        Name = "Coat",
        CategoryId = Guid.CreateVersion7(),
        PriceToman = "185000",
        SaleUnit = SaleUnit.Piece,
        QuantityStep = "1",
        Variants = [.. variants],
    };

    private static ShopProductValues Validate(ShopProductInput input)
    {
        var result = ShopProductValidator.Validate(input, hasFabric: false, hasSizes: true);
        result.Error.ShouldBeNull();
        return result.Value;
    }

    private static string? CodeOf(ShopProductInput input) =>
        ShopProductValidator.Validate(input, hasFabric: false, hasSizes: true).Error?.Code;
}
