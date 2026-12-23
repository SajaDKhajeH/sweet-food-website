using System.Globalization;
using Orak.Modules.Shop.Services;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-04")]
public sealed class ShopCartTests
{
    private static readonly Guid A = Guid.Parse("0198e6a0-0000-7000-8000-00000000000a");
    private static readonly Guid B = Guid.Parse("0198e6a0-0000-7000-8000-00000000000b");

    [Fact]
    public void Text_KeepsVariantsAndQuantitiesInOrder()
    {
        var cart = ShopCart.Parse(null);
        cart.TrySet(B, 2.50m).ShouldBeTrue();
        cart.TrySet(A, 3).ShouldBeTrue();
        cart.TrySet(B, 0.75m).ShouldBeTrue();

        cart.ToString().ShouldBe($"{B:N}-0.75_{A:N}-3");
        ShopCart.Parse(cart.ToString()).Entries.ShouldBe([new(B, 0.75m), new(A, 3)]);

        cart.TrySet(B, 0).ShouldBeTrue();
        cart.Entries.ShouldBe([new(A, 3)]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    [InlineData("_-_-1")]
    [InlineData("{0}")]
    [InlineData("{0}-")]
    [InlineData("{0}-0")]
    [InlineData("{0}--1")]
    [InlineData("{0}-1.555")]
    [InlineData("{0}-1,5")]
    [InlineData("{0}-1e3")]
    [InlineData("{0}-10000000")]
    [InlineData("{0}-99999999999999999999999999999999999999")]
    public void Text_ThatSomebodyChanged_IsLeftOut(string text)
    {
        var line = string.Format(CultureInfo.InvariantCulture, text, A.ToString("N"));

        ShopCart.Parse(line).Entries.ShouldBeEmpty();
        ShopCart.Parse($"{line}_{B:N}-1").Entries.ShouldBe([new(B, 1)]);
    }

    [Fact]
    public void Text_WithTheSameVariantTwice_KeepsTheFirst() =>
        ShopCart.Parse($"{A:N}-1_{A:N}-5").Entries.ShouldBe([new(A, 1)]);

    [Fact]
    public void Cart_HoldsThirtyLines()
    {
        var text = string.Join('_', Enumerable.Range(0, 31).Select(_ => $"{Guid.CreateVersion7():N}-1"));
        var cart = ShopCart.Parse(text);
        cart.Entries.Count.ShouldBe(30);

        cart.TrySet(A, 1).ShouldBeFalse();
        cart.TrySet(cart.Entries[0].VariantId, 9).ShouldBeTrue();
        cart.Entries.Count.ShouldBe(30);

        // Browsers drop a cookie over 4 KB.
        cart.ToString().Length.ShouldBeLessThan(3000);
    }

    [Theory]
    [InlineData("1", "1", "0.5", "10", SaleQuantityProblem.None)]
    [InlineData("1.5", "1", "0.5", "10", SaleQuantityProblem.None)]
    [InlineData("10", "1", "0.5", "10", SaleQuantityProblem.None)]
    [InlineData("0.5", "1", "0.5", "10", SaleQuantityProblem.OffStep)]
    [InlineData("1.25", "1", "0.5", "10", SaleQuantityProblem.OffStep)]
    [InlineData("10.5", "1", "0.5", "10", SaleQuantityProblem.NotEnough)]
    [InlineData("1.3", "1", "0.3", "10", SaleQuantityProblem.None)]
    [InlineData("1", "1", "0.5", "0.99", SaleQuantityProblem.SoldOut)]
    [InlineData("0", "1", "1", "5", SaleQuantityProblem.OffStep)]
    public void Quantity_FollowsTheRules(string quantity, string min, string step, string stock, SaleQuantityProblem expected) =>
        SaleQuantity.Check(D(quantity), D(min), D(step), SaleQuantity.Available(D(stock), D(min), D(step))).ShouldBe(expected);

    [Theory]
    [InlineData("10.4", "1", "0.5", "10")]
    [InlineData("10", "1", "0.4", "9.8")]
    [InlineData("2", "2", "5", "2")]
    [InlineData("1.99", "2", "1", "0")]
    public void Available_IsTheLargestQuantityOnAStep(string stock, string min, string step, string expected) =>
        SaleQuantity.Available(D(stock), D(min), D(step)).ShouldBe(D(expected));

    [Theory]
    [Trait("Feature", "F-SHP-16")]
    [InlineData("2.3", "2", "2.5")]
    [InlineData("0.4", null, "1")]
    [InlineData("0", null, "1")]
    [InlineData("9.9", "9.5", "10")]
    [InlineData("10.1", "10", null)]
    [InlineData("99.3", "10", null)]
    [InlineData("2.5", "2.5", "2.5")]
    public void Nearest_IsWhatCanBeBoughtOnBothSides(string quantity, string? smaller, string? larger) =>
        SaleQuantity.Nearest(D(quantity), 1, 0.5m, 10)
            .ShouldBe((smaller is null ? null : D(smaller), larger is null ? null : D(larger)));

    [Theory]
    [InlineData("185000", "2.5", "462500")]
    [InlineData("999", "0.5", "500")]
    [InlineData("997", "0.5", "499")]
    [InlineData("333", "0.33", "110")]
    [InlineData("1000000000", "9999999.99", "9999999990000000")]
    public void Total_IsWholeTomanWithHalvesRoundedUp(string price, string quantity, string expected) =>
        SaleQuantity.TotalToman(D(price), D(quantity)).ShouldBe(D(expected));

    [Theory]
    [Trait("Feature", "F-SHP-42")]
    [InlineData("2/5", "2.5")]
    [InlineData("\u06F2/\u06F5", "2.5")]
    [InlineData("\u06F2\u066B\u06F5 \u0645\u062A\u0631", "2.5")]
    [InlineData(" 2.5\u0645\u062A\u0631 ", "2.5")]
    [InlineData("3 \u0639\u062F\u062F", "3")]
    [InlineData("1,500/5", "1500.5")]
    [InlineData("1,5", null)]
    [InlineData("2//5", null)]
    [InlineData("1/2/3", null)]
    [InlineData("1.5/2", null)]
    [InlineData("2/", null)]
    [InlineData("/5", null)]
    [InlineData("2/555", null)]
    [InlineData("\u0645\u062A\u0631", null)]
    [InlineData("2 \u0645\u062A\u0631 3", null)]
    public void Quantity_IsReadAsPeopleWriteIt(string typed, string? expected)
    {
        SaleQuantity.TryParse(typed, out var quantity).ShouldBe(expected is not null);
        if (expected is not null)
        {
            quantity.ShouldBe(D(expected));
        }
    }

    [Theory]
    [Trait("Feature", "F-SHP-42")]
    [InlineData("1", "0.5", "40", "1 1.5 2 3 5")]
    [InlineData("0.5", "0.5", "2", "0.5 1 1.5 2")]
    [InlineData("0.5", "0.1", "9.9", "1 1.5 2 3 5")]
    [InlineData("2", "1", "4", "2 3 4")]
    [InlineData("1", "1", "1", "")]
    [InlineData("1.2", "0.7", "9", "")]
    public void Quick_OffersOnlyWhatCanBeBought(string min, string step, string available, string expected) =>
        string.Join(' ', SaleQuantity.Quick(D(min), D(step), D(available)).Select(q => q.ToString("0.##", CultureInfo.InvariantCulture)))
            .ShouldBe(expected);

    private static decimal D(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);
}
