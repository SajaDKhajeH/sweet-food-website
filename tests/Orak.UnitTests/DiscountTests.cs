using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Shouldly;

namespace Orak.UnitTests;

/// <summary>The calculation of the discounts and the form that makes them (DISCOUNT-PRODUCT-PLAN.md §4).</summary>
public sealed class DiscountTests
{
    private static readonly Guid Crepe = Guid.CreateVersion7();
    private static readonly Guid Linen = Guid.CreateVersion7();
    private static readonly Guid Dresses = Guid.CreateVersion7();
    private static readonly Guid Shirts = Guid.CreateVersion7();

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public void Plan_TheWholeExample_ComesOutAsWritten()
    {
        DiscountRule[] live =
        [
            Rule(DiscountKind.ProductSale, 20) with { Scope = DiscountScope.Products, TargetIds = new HashSet<Guid> { Crepe } },
            Tiers((5, 5), (10, 10)),
        ];
        ShopCartLine[] lines = [Line(500_000, 6, live), Line(300_000, 3, live, Linen, Shirts)];

        var result = DiscountMath.ForOrder(Rule(DiscountKind.Code, 10) with { MaxAmountToman = 200_000 }, lines);
        var price = new CartPrice(lines, new CartDiscount(Guid.Empty, "Yalda", "YALDA", result.AmountToman, result.Shares!));

        lines.Select(l => (l.PriceToman, l.TotalToman)).ShouldBe([(400_000, 2_400_000), (300_000, 900_000)]);
        result.Shares.ShouldBe([0, 90_000]);
        (price.ListToman, price.LinesToman, price.GoodsToman, price.SavedToman).ShouldBe((3_900_000, 3_300_000, 3_210_000, 690_000));
    }

    [Theory]
    [Trait("Feature", "F-SHP-45")]
    [InlineData(500_000, DiscountValueKind.Percent, 20, 400_000, 20)]
    [InlineData(185_000, DiscountValueKind.Percent, 15, 157_000, 15)] // 157,250
    [InlineData(6_480, DiscountValueKind.Percent, 10, 5_800, 10)] // 5,832
    [InlineData(1_001, DiscountValueKind.Percent, 10, 900, 10)] // 900.9
    [InlineData(500_000, DiscountValueKind.Percent, 90, 50_000, 90)]
    [InlineData(185_000, DiscountValueKind.Amount, 25_000, 160_000, 13)] // 13.5%
    [InlineData(185_000, DiscountValueKind.Amount, 500, 184_000, 0)]
    [InlineData(20_000, DiscountValueKind.Amount, 18_000, 2_000, 90)]
    [InlineData(20_000, DiscountValueKind.Amount, 18_001, 20_000, 0)] // More than 90% off: it does not fit this price.
    [InlineData(1, DiscountValueKind.Percent, 10, 1, 0)] // Nothing whole is left.
    public void PriceOf_Sale_IsRoundedDownAndNeverTooLow(int list, DiscountValueKind kind, int value, int toman, int percent)
    {
        var price = PriceOf(list, Rule(DiscountKind.ProductSale, value) with { ValueKind = kind });

        (price.Toman, price.Steps[0].Percent, price.IsOnSale).ShouldBe((toman, percent, toman < list));
        price.HasTiers.ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-SHP-45")]
    public void PriceOf_ManyDiscounts_TakesTheBestAndNeverTwo()
    {
        var (small, large) = (Rule(DiscountKind.ProductSale, 10), Rule(DiscountKind.ProductSale, 30));
        DiscountRule[] others =
        [
            Rule(DiscountKind.ProductSale, 50) with { Scope = DiscountScope.Products, TargetIds = new HashSet<Guid> { Linen } },
            Rule(DiscountKind.ProductSale, 50) with { Scope = DiscountScope.Categories, TargetIds = new HashSet<Guid> { Shirts } },
            Rule(DiscountKind.ProductSale, 50) with { Scope = DiscountScope.Categories, TargetIds = new HashSet<Guid>() },
            Rule(DiscountKind.Code, 50),
            Rule(DiscountKind.Cart, 50),
        ];

        var price = PriceOf(100_000, [small, .. others, large]);

        (price.Toman, price.Steps.Single().DiscountId).ShouldBe((70_000, large.Id));
    }

    [Fact]
    [Trait("Feature", "F-SHP-46")]
    public void PriceOf_Tiers_ShowsOnlyTheStepsThatAreBetterThanTheSale()
    {
        var sale = Rule(DiscountKind.ProductSale, 10);

        var alone = PriceOf(400_000, Tiers((5, 5), (10, 15)));
        alone.Steps.Select(s => (s.From, s.Toman, s.Percent)).ShouldBe([(0, 400_000, 0), (5, 380_000, 5), (10, 340_000, 15)]);
        (alone.IsOnSale, alone.HasTiers).ShouldBe((false, true));
        (alone.At(4.99m).Toman, alone.At(5).Toman, alone.At(100).Toman).ShouldBe((400_000, 380_000, 340_000));
        (alone.After(4)!.From, alone.After(5)!.From, alone.After(10)).ShouldBe((5, 10, null));

        PriceOf(400_000, Tiers((5, 5), (10, 15)), sale).Steps.Select(s => (s.From, s.Toman)).ShouldBe([(0, 360_000), (10, 340_000)]);
        DiscountMath.PriceOf(400_000, Crepe, Dresses, SaleUnit.Piece, [Tiers((5, 5))]).HasTiers.ShouldBeFalse("they count metres");
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public void ForOrder_SharesAddUpToTheAmount()
    {
        ShopCartLine[] lines = [Line(33_333, 1), Line(33_333, 1), Line(33_333, 1)];

        var result = DiscountMath.ForOrder(Rule(DiscountKind.Code, 10), lines);

        result.AmountToman.ShouldBe(9_999);
        result.Shares!.Sum().ShouldBe(9_999);
        DiscountMath.ForOrder(Rule(DiscountKind.Code, 10_000) with { ValueKind = DiscountValueKind.Amount }, lines).Shares.ShouldBe([3334, 3333, 3333]);
    }

    [Theory]
    [Trait("Feature", "F-SHP-47")]
    [InlineData(10, null, 10_000)]
    [InlineData(10, 5_000, 5_000)]
    [InlineData(90, null, 90_000)]
    public void AmountOf_Percent_StopsAtItsLimit(int percent, int? most, int expected) =>
        DiscountMath.AmountOf(Rule(DiscountKind.Code, percent) with { MaxAmountToman = most }, 100_000).ShouldBe(expected);

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public void AmountOf_LargeAmount_LeavesATenth() =>
        DiscountMath.AmountOf(Rule(DiscountKind.Code, 200_000) with { ValueKind = DiscountValueKind.Amount }, 100_000).ShouldBe(90_000);

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public void ForOrder_CountsOnlyTheGoodsItIsFor()
    {
        var sale = Rule(DiscountKind.ProductSale, 20) with { Scope = DiscountScope.Products, TargetIds = new HashSet<Guid> { Crepe } };
        ShopCartLine[] lines = [Line(100_000, 2, [sale]), Line(100_000, 1, [sale], Linen, Shirts)];
        var code = Rule(DiscountKind.Code, 10);
        DiscountRule For(params Guid[] products) => code with { Scope = DiscountScope.Products, TargetIds = products.ToHashSet() };

        DiscountMath.ForOrder(code, lines).AmountToman.ShouldBe(10_000);
        DiscountMath.ForOrder(code with { IncludesDiscounted = true }, lines).AmountToman.ShouldBe(26_000);
        DiscountMath.ForOrder(For(Crepe), lines).Problem.ShouldBe(CodeProblem.OnlyDiscounted);
        DiscountMath.ForOrder(For(Guid.NewGuid()), lines).Problem.ShouldBe(CodeProblem.NotForGoods);
        DiscountMath.ForOrder(code with { MinGoodsToman = 100_000 }, lines).Problem.ShouldBe(CodeProblem.None);
        var below = DiscountMath.ForOrder(code with { MinGoodsToman = 100_001 }, lines);
        (below.Problem, below.GoodsToman).ShouldBe((CodeProblem.BelowMinimum, 100_000));
        DiscountMath.ForOrder(code, []).Problem.ShouldBe(CodeProblem.NotForGoods);
    }

    [Theory]
    [Trait("Feature", "F-SHP-47")]
    [InlineData(" yalda-۱۴ ", "YALDA-14", true)]
    [InlineData("ya lda", "YALDA", true)]
    [InlineData("AB", "AB", false)]
    [InlineData("-AB", "-AB", false)]
    [InlineData("A_B", "A_B", false)]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", "ABCDEFGHIJKLMNOPQRSTU", false)]
    [InlineData("یلدا", "یلدا", false)]
    [InlineData(null, "", false)]
    public void Code_IsReadAsPeopleTypeIt(string? typed, string expected, bool isValid)
    {
        DiscountCode.Normalize(typed).ShouldBe(expected);
        DiscountCode.IsValid(expected).ShouldBe(isValid);
    }

    [Fact]
    [Trait("Feature", "F-SHP-48")]
    public void Code_Created_IsValidAndNotGuessed() =>
        Enumerable.Range(0, 200).Select(_ => DiscountCode.Create()).ShouldSatisfyAllConditions(
            codes => codes.ShouldAllBe(c => DiscountCode.IsValid(c) && !c.Contains('O') && !c.Contains('0')),
            codes => codes.Distinct().Count().ShouldBeGreaterThan(195));

    [Fact]
    [Trait("Feature", "F-SHP-48")]
    public void Validate_Dates_AreWholeDaysOfTehran()
    {
        var values = Valid(i => (i.StartDate, i.EndDate) = ("۱۴۰۵/۱۰/۱", "1405/10/3"));
        (values.StartsAt, values.EndsAt).ShouldBe((At("2026-12-21T20:30:00Z"), At("2026-12-24T20:30:00Z")));

        values = Valid(i => (i.StartDate, i.StartTime, i.EndDate, i.EndTime) = ("1405/10/1", "۱۸:۳۰", "1405/10/1", "20"));
        (values.StartsAt, values.EndsAt).ShouldBe((At("2026-12-22T15:00:00Z"), At("2026-12-22T16:30:00Z")));

        static DateTimeOffset? At(string text) => DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
    }

    public static TheoryData<string, string, Action<DiscountInput>> Mistakes => new()
    {
        { "shop.catalog.name_required", nameof(DiscountInput.Name), i => i.Name = " " },
        { "shop.discount.percent_invalid", nameof(DiscountInput.Percent), i => i.Percent = "0" },
        { "shop.discount.percent_invalid", nameof(DiscountInput.Percent), i => i.Percent = "91" },
        { "shop.discount.percent_invalid", nameof(DiscountInput.Percent), i => i.Percent = "12.5" },
        { "shop.discount.percent_invalid", nameof(DiscountInput.Percent), i => i.Percent = null },
        { "shop.discount.amount_invalid", nameof(DiscountInput.AmountToman), i => (i.ValueKind, i.AmountToman) = (DiscountValueKind.Amount, "0") },
        { "shop.discount.amount_invalid", nameof(DiscountInput.AmountToman), i => (i.ValueKind, i.AmountToman) = (DiscountValueKind.Amount, null) },
        { "shop.discount.amount_invalid", nameof(DiscountInput.MinGoodsToman), i => i.Kind = DiscountKind.Cart },
        { "shop.discount.tiers_invalid", nameof(DiscountInput.Tiers), i => i.Kind = DiscountKind.Quantity },
        { "shop.discount.tiers_invalid", nameof(DiscountInput.Tiers), i => (i.Kind, i.Tiers) = (DiscountKind.Quantity, [new() { From = "5", Percent = "10" }, new() { From = "10", Percent = "10" }]) },
        { "shop.discount.tiers_invalid", nameof(DiscountInput.Tiers), i => (i.Kind, i.Tiers) = (DiscountKind.Quantity, [new() { From = "5", Percent = "10" }, new() { From = "5", Percent = "12" }]) },
        { "shop.discount.tiers_invalid", nameof(DiscountInput.Tiers), i => (i.Kind, i.SaleUnit, i.Tiers) = (DiscountKind.Quantity, SaleUnit.Piece, [new() { From = "1.5", Percent = "10" }]) },
        { "shop.discount.targets_required", nameof(DiscountInput.CategoryIds), i => i.Scope = DiscountScope.Categories },
        { "shop.discount.targets_required", nameof(DiscountInput.ProductIds), i => i.Scope = DiscountScope.Products },
        { "shop.discount.time_invalid", nameof(DiscountInput.StartDate), i => i.StartDate = "1405/13/1" },
        { "shop.discount.time_invalid", nameof(DiscountInput.StartTime), i => (i.StartDate, i.StartTime) = ("1405/10/1", "25:00") },
        { "shop.discount.time_invalid", nameof(DiscountInput.EndDate), i => i.EndTime = "12:00" },
        { "shop.discount.ends_before_start", nameof(DiscountInput.EndDate), i => (i.StartDate, i.EndDate) = ("1405/10/2", "1405/10/1") },
        { "shop.discount.code_invalid", nameof(DiscountInput.Code), i => i.Kind = DiscountKind.Code },
        { "shop.discount.limit_invalid", nameof(DiscountInput.MaxUses), i => (i.Kind, i.Code, i.MaxUses) = (DiscountKind.Code, "ABC", "0") },
        { "shop.discount.limit_invalid", nameof(DiscountInput.MaxUsesPerBuyer), i => (i.Kind, i.Code, i.MaxUsesPerBuyer) = (DiscountKind.Code, "ABC", "1.5") },
    };

    [Theory]
    [Trait("Feature", "F-SHP-48")]
    [MemberData(nameof(Mistakes), DisableDiscoveryEnumeration = true)]
    public void Validate_Mistake_NamesTheField(string code, string field, Action<DiscountInput> change)
    {
        var input = new DiscountInput { Name = "Yalda", Percent = "20" };
        change(input);

        var error = DiscountValidator.Validate(input).Error.ShouldNotBeNull();

        (error.Code, error.Details!["field"]).ShouldBe((code, field));
    }

    [Fact]
    [Trait("Feature", "F-SHP-48")]
    public void Validate_WhatBelongsToAnotherKind_IsNotStored()
    {
        var values = Valid(i =>
        {
            (i.Code, i.MaxUses, i.MinGoodsToman, i.MaxAmountToman, i.BuyerMobile) = ("ABC", "x", "y", "z", "w");
            (i.IncludesDiscounted, i.IsFirstPurchaseOnly, i.ValueKind) = (true, true, DiscountValueKind.FreeShipping);
        });

        (values.Code, values.MaxUses, values.MinGoodsRial, values.MaxAmountRial, values.BuyerMobile, values.SaleUnit).ShouldBe((null, null, null, null, null, null));
        (values.IncludesDiscounted, values.IsFirstPurchaseOnly, values.ValueKind, values.Value).ShouldBe((false, false, DiscountValueKind.Percent, 20));
    }

    private static DiscountValues Valid(Action<DiscountInput> change)
    {
        var input = new DiscountInput { Name = "Yalda", Percent = "20" };
        change(input);
        return DiscountValidator.Validate(input).Value;
    }

    private static DiscountRule Rule(DiscountKind kind, decimal value) => new(
        Guid.NewGuid(), kind, "Rule", DiscountValueKind.Percent, value, null, null, DiscountScope.All, new HashSet<Guid>(), null, [], null, null, null, false);

    private static DiscountRule Tiers(params (decimal From, decimal Percent)[] tiers) =>
        Rule(DiscountKind.Quantity, 0) with { SaleUnit = SaleUnit.Metre, Tiers = tiers };

    private static ProductPrice PriceOf(decimal list, params DiscountRule[] live) => DiscountMath.PriceOf(list, Crepe, Dresses, SaleUnit.Metre, live);

    private static ShopCartLine Line(decimal list, decimal quantity, DiscountRule[]? live = null, Guid? product = null, Guid? category = null) => new(
        product ?? Crepe, Guid.NewGuid(), category ?? Dresses, "Name", "slug", null, null, null, SaleUnit.Metre,
        DiscountMath.PriceOf(list, product ?? Crepe, category ?? Dresses, SaleUnit.Metre, live ?? []), 1, 0.5m, 100, quantity, [], null);
}
