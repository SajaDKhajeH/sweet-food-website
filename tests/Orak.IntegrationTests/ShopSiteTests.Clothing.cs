using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>The site of a shop for clothing: a size has to be chosen, or the garment is sewn to the measures of the buyer (SHOP.md §12).</summary>
public sealed partial class ShopSiteTests
{
    private const string Sewn = "دوخت با اندازه خودتان";

    [Fact]
    [Trait("Feature", "F-SHP-50")]
    public async Task Garment_AsksForASizeAndChoosesNoneByItself()
    {
        await OpenClothingShop();
        await AddCoat();

        var html = await Html("/shop/p/coat");

        html.ShouldNotContain("پارچه");
        html.ShouldNotContain("تومان / عدد");
        html.ShouldContain("۱۸۵٬۰۰۰ تومان");
        SizesOn(html).ShouldBe([("38", false, false), ("40", false, false), ("42", true, false), ("*", false, false)]);
        Regex.Count(html, "<button name=\"color\"").ShouldBe(2, "each colour is there once");
        html.ShouldContain("قد مدل ۱۷۲ سانت است و سایز ۳۸ پوشیده است.");
        html.ShouldContain(Sewn);
        html.ShouldContain("۱۰ روز کاری");

        // Chosen before another colour, sent back by the cart, or not there at all.
        var (red40, blue40) = (await SizeOf("Red", "40"), await SizeOf("Blue", "40"));
        SizesOn(await Html($"/shop/p/coat?variant={red40:N}")).ShouldBe([("38", false, false), ("40", false, true), ("42", true, false), ("*", false, false)]);
        SizesOn(await Html($"/shop/p/coat?variant={red40:N}&color={blue40:N}")).ShouldBe([("40", false, true)]);
        SizesOn(await Html($"/shop/p/coat?variant={await SizeOf("Red", "42"):N}")).ShouldAllBe(s => !s.IsChosen);
        SizesOn(await Html("/shop/p/coat?variant=x")).ShouldAllBe(s => !s.IsChosen);
    }

    [Fact]
    [Trait("Feature", "F-SHP-51")]
    public async Task Garment_ShowsItsSizeChart()
    {
        await OpenClothingShop();
        await AddCoat();
        var html = await Html("/shop/p/coat");

        html.ShouldContain("id=\"size-guide\"");
        html.ShouldContain("data-value=\"2:92.5\"");
        html.ShouldContain("Take &lt;b&gt;one&lt;/b&gt; more");
        html.ShouldNotContain("<b>one</b>");
        Regex.Count(html, "data-measure=").ShouldBe(2);

        // A chart with other names cannot answer for the sizes of this garment.
        await Change(db => db.Set<ShopProductVariant>().ExecuteUpdateAsync(s => s.SetProperty(v => v.SizeName, v => "T" + v.SizeName), Ct));
        (await Html("/shop/p/coat")).ShouldNotContain("data-measure=");
        await Change(db => db.Set<ShopProductVariant>().ExecuteUpdateAsync(s => s.SetProperty(v => v.SizeName, v => v.SizeName!.Substring(1)), Ct));
        Regex.Count(await Html("/shop/p/coat"), "data-measure=").ShouldBe(2);

        // Of the garment itself nobody knows which measures of a body it fits.
        await Change(db => db.Set<SizeChart>().ExecuteUpdateAsync(s => s.SetProperty(c => c.Kind, SizeChartKind.Garment), Ct));
        html = await Html("/shop/p/coat");
        html.ShouldContain("id=\"size-guide\"");
        html.ShouldNotContain("data-measure=");
    }

    [Fact]
    [Trait("Feature", "F-SHP-50")]
    public async Task Cart_WithoutASize_LeadsBackToTheGarment()
    {
        await OpenClothingShop();
        await AddCoat();

        var response = await Post("Add", null, ("quantity", "1"));
        response.StatusCode.ShouldBeOneOf(HttpStatusCode.Redirect, HttpStatusCode.SeeOther, HttpStatusCode.BadRequest, HttpStatusCode.NotFound);

        var red40 = await SizeOf("Red", "40");
        var added = await Post("Add", null, ("variant", $"{red40:N}"), ("quantity", "1"));
        var cart = Cookie(added);
        cart.ShouldBe($"{red40:N}-1");
        (await Read("/cart", cart)).ShouldContain("سایز ۴۰");

        // Too many of one size say so on the page of that size.
        var tooMany = await Post("Add", null, ("variant", $"{red40:N}"), ("quantity", "4"));
        var html = await Html(tooMany.Headers.Location!.OriginalString);
        SizesOn(html).Single(s => s.IsChosen).Size.ShouldBe("40");
    }

    [Fact]
    [Trait("Feature", "F-SHP-52")]
    public async Task Sewn_AsksForTheMeasuresAndKeepsThemWithTheOrder()
    {
        await OpenClothingShop();
        await AddCoat();
        var (sewn, ready) = (await SizeOf("Red", SizeNames.MadeToMeasure), await SizeOf("Red", "38"));
        var cart = $"{sewn:N}-1_{ready:N}-1";
        var form = await OpenCheckout(cart);
        string Field(BodyMeasure measure, Guid? variant = null) => $"Input.Measures[{variant ?? sewn:N}-{(int)measure}]";
        form.Html.ShouldContain($"name=\"{Field(BodyMeasure.Bust)}\"");
        form.Html.ShouldContain($"name=\"{Field(BodyMeasure.Length)}\"");
        form.Html.ShouldNotContain($"name=\"{Field(BodyMeasure.Hip)}\"");
        form.Html.ShouldNotContain($"name=\"{Field(BodyMeasure.Bust, ready)}\"");

        foreach (var wrong in new[] { "", "9", "251", "92.55", "x" })
        {
            var refused = await SendCheckout(form, cart, (Field(BodyMeasure.Bust), wrong), (Field(BodyMeasure.Length), "110"));
            refused.StatusCode.ShouldBe(HttpStatusCode.OK, wrong);
            var html = await refused.Content.ReadAsStringAsync(Ct);
            html.ShouldContain("اندازه را به سانت بنویسید، از ۱۰ تا ۲۵۰", customMessage: wrong);
            html.ShouldContain("value=\"110\"", customMessage: wrong);
        }

        (await Orders()).ShouldBeEmpty();
        var paid = await SendCheckout(
            form,
            cart,
            (Field(BodyMeasure.Bust), "۹۲٫۵"),
            (Field(BodyMeasure.Length), "110"),
            (Field(BodyMeasure.Hip), "100"),
            (Field(BodyMeasure.Bust, ready), "90"));

        IsAtGateway(paid).ShouldBeTrue();
        var order = (await Orders()).ShouldHaveSingleItem();
        order.Lines.OrderBy(l => l.SizeName).Select(l => (l.SizeName, l.Measures)).ShouldBe([("*", "2:92.5;64:110"), ("38", null)], ignoreOrder: true);
        (await Stock(sewn), await Stock(ready)).ShouldBe((1m, 1m));
        var page = await Html($"/order/{order.AccessToken}");
        page.ShouldContain("۹۲٫۵");
        page.ShouldContain("سایز ۳۸");

        // Who cancels makes room for another one.
        (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.Other, Ct))).IsSuccess.ShouldBeTrue();
        (await Stock(sewn)).ShouldBe(2);
    }

    [Fact]
    [Trait("Feature", "F-SHP-52")]
    public async Task Sewn_WrittenDownByTheStaff_NeedsTheMeasuresToo()
    {
        await OpenClothingShop();
        await AddCoat();
        var sewn = await SizeOf("Red", SizeNames.MadeToMeasure);
        var offered = (await Manual(s => s.SearchAsync("*", Ct))).Value;
        offered.Single(p => p.VariantId == sewn).AskedMeasures.ShouldBe([BodyMeasure.Bust, BodyMeasure.Length]);

        var line = new ManualOrderLineInput { VariantId = sewn, Quantity = "1" };
        line.Measures[BodyMeasure.Bust] = "92.5";
        var input = new ManualOrderInput { Source = OrderSource.InStore, Lines = [line], PaymentMethod = ManualPaymentMethod.Cash };
        var refused = (await Manual(s => s.PlaceAsync(Guid.CreateVersion7(), input, Ct))).Error.ShouldNotBeNull();
        refused.Code.ShouldBe("shop.size.measure_invalid");

        line.Measures[BodyMeasure.Length] = "110";
        var id = (await Manual(s => s.PlaceAsync(Guid.CreateVersion7(), input, Ct))).Value;
        (await Handle(s => s.GetAsync(id, Ct))).Value.Details.Lines.Single().Measures.ToString().ShouldBe("2:92.5;64:110");
        (await Stock(sewn)).ShouldBe(1);

        // Nobody else can wear it, whatever the form says.
        var back = (await Returns(s => s.StartAsync(id, Ct))).Value.Input;
        back.Reason = OrderReturnReason.WrongSize;
        (back.Lines[0].Quantity, back.Lines[0].AmountToman, back.Lines[0].Restock) = ("1", "185000", true);
        (await Returns(s => s.CreateAsync(id, back, Ct))).Error.ShouldBeNull();
        (await Stock(sewn)).ShouldBe(1);
        (await Handle(s => s.GetAsync(id, Ct))).Value.Returns.Single().Lines.Single().IsRestocked.ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-SHP-53")]
    public async Task List_BySize_FindsOnlyWhatCanBeBoughtInIt()
    {
        await OpenClothingShop();
        var category = await AddCoat();
        await AddProduct(category, "Skirt", p => Dress(p, [new() { ColorName = "Green", SizeName = "42", Stock = "1" }]));
        await AddProduct(category, "Scarf", p => Dress(p, [new() { Stock = "1" }]));

        (await Found("size=38")).ShouldBe(["coat"]);
        (await Found("size=42")).ShouldBe(["skirt"], "the coat is sold out in it");
        (await Found("size=40&size=42")).ShouldBe(["coat", "skirt"], ignoreOrder: true);
        (await Found("size=%DB%B4%DB%B0")).ShouldBe(["coat"]);
        (await Found("size=99")).ShouldBeEmpty();

        // In that colour and that size at once.
        (await Found("size=38&color=Blue")).ShouldBeEmpty();
        (await Found("size=40&color=Blue")).ShouldBe(["coat"]);

        var html = await Html("/shop");
        Regex.Matches(html, "name=\"size\" value=\"([^\"]+)\"").Select(m => m.Groups[1].Value).Distinct().ShouldBe(["38", "40", "42"]);
        (await Html("/")).ShouldContain("/shop?size=38");

        async Task<List<string>> Found(string query) =>
            [.. Card().Matches(await Html($"/shop?{query}")).Select(m => m.Groups["href"].Value.Split('/')[^1].Split('?')[0])];
    }

    [Fact]
    [Trait("Feature", "F-SHP-53")]
    public async Task Garment_ShowsWhatItIsWornWith_AsLongAsThatIsPublished()
    {
        await OpenClothingShop();
        var category = await AddCoat();
        var scarf = await AddProduct(category, "Scarf", p => Dress(p, [new() { Stock = "1" }]));
        await AddProduct(category, "Skirt", p => Dress(p, [new() { SizeName = "38", Stock = "1" }], p => p.MatchIds = [scarf]));

        (await Html("/shop/p/skirt")).ShouldContain("با این ست کنید");
        await Change(db => db.Set<ShopProduct>().Where(p => p.Id == scarf)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, SharedKernel.Publishing.PublishStatus.Draft), Ct));
        (await Html("/shop/p/skirt")).ShouldNotContain("با این ست کنید");
    }

    /// <summary>One that takes orders.</summary>
    private async Task OpenClothingShop()
    {
        (_address, _tenant) = await AddTenant(Vertical.ClothingShop);
        _kind = Vertical.ClothingShop;
        await EnableOrdering();
        await InTenant(s => s.GetRequiredService<ShippingMethodService>()
            .SaveAsync(null, new ShippingMethodInput { Name = "Post", PriceToman = "45000" }, Ct));
    }

    /// <summary>Red in 38 to 42, the last of them sold out, and sewn to measure; blue in 40 only.</summary>
    /// <returns>Its category.</returns>
    private async Task<Guid> AddCoat()
    {
        var category = await AddCategory("Coats");
        var chart = await InTenant(s => s.GetRequiredService<SizeChartService>().SaveAsync(
            null,
            new SizeChartInput
            {
                Name = "Coats",
                Note = "Take <b>one</b> more",
                Measures = [BodyMeasure.Bust, BodyMeasure.Waist],
                Rows =
                [
                    new() { Size = "38", Values = new() { [BodyMeasure.Bust] = "88", [BodyMeasure.Waist] = "72" } },
                    new() { Size = "40", Values = new() { [BodyMeasure.Bust] = "92.5", [BodyMeasure.Waist] = "76" } },
                ],
            },
            Ct));
        await AddProduct(category, "Coat", p => Dress(
            p,
            [
                new() { ColorName = "Red", SizeName = "38", Stock = "2" },
                new() { ColorName = "Red", SizeName = "40", Stock = "3" },
                new() { ColorName = "Red", SizeName = "42", Stock = "0" },
                new() { ColorName = "Red", SizeName = SizeNames.MadeToMeasure, Stock = "2" },
                new() { ColorName = "Blue", SizeName = "40", Stock = "1" },
            ],
            p => (p.SizeChartId, p.ModelHeightCm, p.ModelSize, p.AskedMeasures, p.PreparationDays) =
                (chart, "172", "38", [BodyMeasure.Bust, BodyMeasure.Length], "10")));
        return category;
    }

    private static void Dress(ShopProductInput product, List<ShopProductVariantInput> variants, Action<ShopProductInput>? change = null)
    {
        (product.SaleUnit, product.QuantityStep, product.Variants) = (SaleUnit.Piece, "1", variants);
        change?.Invoke(product);
    }

    private async Task<Guid> SizeOf(string color, string size)
    {
        var id = Guid.Empty;
        await Change(async db => id = await db.Set<ShopProductVariant>()
            .Where(v => v.ColorName == color && v.SizeName == size).Select(v => v.Id).SingleAsync(Ct));
        return id;
    }

    /// <returns>The sizes in the sequence of the page.</returns>
    private static List<(string Size, bool IsGone, bool IsChosen)> SizesOn(string html) =>
    [
        .. SizeChoice().Matches(html).Select(m => m.Value)
            .Select(i => (Regex.Match(i, "data-size=\"([^\"]+)\"").Groups[1].Value, i.Contains(" disabled"), i.Contains(" checked"))),
    ];

    [GeneratedRegex("<input type=\"radio\" name=\"variant\"[^>]*>")]
    private static partial Regex SizeChoice();
}
