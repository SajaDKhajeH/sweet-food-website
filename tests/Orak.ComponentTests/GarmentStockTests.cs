using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Web.Cms.Components.Pages.Shop;

namespace Orak.ComponentTests;

[Trait("Feature", "F-SHP-50")]
public sealed class GarmentStockTests
{
    [Fact]
    public void Table_IsReadFromTheVariantsAndWrittenBack()
    {
        var (first, second) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var input = new ShopProductInput
        {
            Variants =
            [
                new() { Id = first, ColorName = "Red", ColorHex = "#8b0000", SizeName = "40", Stock = "2" },
                new() { Id = second, ColorName = "Blue", SizeName = "38", Stock = "0" },
            ],
        };

        var stock = GarmentStock.From(input);

        stock.Sizes.ShouldBe(["38", "40"]);
        stock.Colors.Select(c => c.Look.ColorName).ShouldBe(["Red", "Blue"]);
        stock.Colors[0].CellOf("38").Stock.ShouldBeNull("it is not offered");

        stock.Colors[0].CellOf("38").Stock = "5";
        stock.Colors[0].Look.ColorName = "Dark red";
        stock.WriteTo(input);

        // Sold out is offered, empty is not.
        input.Variants.Select(v => (v.Id, v.ColorName, v.SizeName, v.Stock))
            .ShouldBe([(null, "Dark red", "38", "5"), (first, "Dark red", "40", "2"), (second, "Blue", "38", "0")]);
        stock.PlaceOf(stock.Colors[1].CellOf("38")).ShouldBe(2);
        stock.PlaceOf(stock.Colors[1].CellOf("40")).ShouldBeNull();
        stock.PlacesOf(stock.Colors[0]).ShouldBe([0, 1]);
    }

    [Fact]
    public void RemovedSize_ComesBackWithItsNumbers()
    {
        var input = new ShopProductInput { Variants = [new() { SizeName = "38", Stock = "2" }, new() { SizeName = "40", Stock = "3" }] };
        var stock = GarmentStock.From(input);

        stock.RemoveSize("40");
        stock.WriteTo(input);
        input.Variants.ShouldHaveSingleItem().SizeName.ShouldBe("38");

        stock.AddSizes(["\u06F4\u06F0", " ", "36", "40"]);
        stock.Sizes.ShouldBe(["36", "38", "40"]);
        stock.WriteTo(input);
        input.Variants.Select(v => (v.SizeName, v.Stock)).ShouldBe([("38", "2"), ("40", "3")]);
    }

    [Fact]
    public void SizesThatTheChartDoesNotKnow_AreNamed()
    {
        var stock = GarmentStock.From(new() { Variants = [new() { SizeName = "38" }, new() { SizeName = "M" }, new() { SizeName = SizeNames.MadeToMeasure }] });

        stock.MissingIn(new(Guid.Empty, "Women", SizeChartKind.Body, ["36", "38"], 0)).ShouldBe(["M"]);
    }

    [Fact]
    public void ColourWithoutAnyNumber_IsNotLost()
    {
        var input = new ShopProductInput { Variants = [new() { ColorName = "Red", SizeName = "38", Stock = "2" }, new() { ColorName = "Blue", SizeName = "38", Stock = "1" }] };
        var stock = GarmentStock.From(input);
        stock.Colors[1].CellOf("38").Stock = " ";
        stock.Colors.Add(new(new()));

        stock.WriteTo(input);

        // The service says what is missing; a row nobody has filled in counts for nothing.
        input.Variants.Select(v => (v.ColorName, v.Stock)).ShouldBe([("Red", "2"), ("Blue", " ")]);
        stock.PlaceOf(stock.Colors[1].CellOf("38")).ShouldBe(1);
    }

    [Fact]
    public void WithoutSizes_ThereIsOneNumberForEachColour()
    {
        var input = new ShopProductInput { Variants = [new() { ColorName = "Red", Stock = "2" }] };
        var stock = GarmentStock.From(input);

        stock.Sizes.ShouldBeEmpty();
        stock.IsMadeToMeasure.ShouldBeFalse();
        stock.Columns.Count.ShouldBe(1);
        stock.WriteTo(input);
        input.Variants.ShouldHaveSingleItem().SizeName.ShouldBeNull();
    }
}
