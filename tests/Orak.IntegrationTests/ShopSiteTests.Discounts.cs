using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Reports;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Time;

namespace Orak.IntegrationTests;

/// <summary>Discounts on the site, in orders, returns and reports (ADR-0021).</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-45")]
    public async Task Sale_ShowsThePriceBeforeOnEveryPage()
    {
        await EnableOrdering();
        var (curtain, dress) = (await AddCategory("Curtain"), await AddCategory("Dress"));
        await AddProduct(curtain, "Velvet");
        await AddProduct(dress, "Linen", p => p.PriceToman = "160000");
        foreach (var path in new[] { "/", "/shop", "/shop/p/velvet" })
        {
            (await Html(path)).ShouldNotContain("sale", customMessage: path);
        }

        await Discount(i => (i.Percent, i.Scope, i.CategoryIds) = ("20", DiscountScope.Categories, [curtain]));

        foreach (var path in new[] { "/", "/shop", "/shop/c/curtain", "/shop/p/velvet" })
        {
            var html = await Html(path);
            html.ShouldContain("<strong>۱۴۸٬۰۰۰</strong> تومان / متر</ins>", customMessage: path);
            html.ShouldContain("۱۸۵٬۰۰۰ تومان</del>", customMessage: path);
            html.ShouldContain("۲۰٪ تخفیف", customMessage: path);
            html.ShouldContain("href=\"/shop?sale=1\"", customMessage: path);
        }

        (await Html("/")).ShouldContain("تخفیف‌های این روزها");
        (await Html("/shop/p/velvet")).ShouldContain("هر متر ۳۷٬۰۰۰ تومان ارزان‌تر");
        (await Html("/shop/p/linen")).ShouldNotContain("<del>");
        var cart = await Read("/cart", $"{await Variant("velvet"):N}-2_{await Variant("linen"):N}-1");
        cart.ShouldContain("<strong>۲۹۶٬۰۰۰ تومان</strong>");
        Sums(cart).ShouldBe(["قیمت کالاها ۵۳۰٬۰۰۰ تومان", "تخفیف کالاها −۷۴٬۰۰۰ تومان", "جمع سبد: ۴۵۶٬۰۰۰ تومان"]);
        cart.ShouldContain("سود شما از این خرید: ۷۴٬۰۰۰ تومان");
    }

    [Fact]
    [Trait("Feature", "F-SHP-45")]
    public async Task Sale_ListSortsAndFiltersByThePriceOfNow()
    {
        var category = await AddCategory("Curtain");
        var velvet = await AddProduct(category, "Velvet");
        await AddProduct(category, "Linen", p => p.PriceToman = "160000");
        await AddProduct(category, "Silk", p => p.PriceToman = "400000");
        await Discount(i => (i.Percent, i.Scope, i.ProductIds) = ("20", DiscountScope.Products, [velvet]));

        Found(await Html("/shop?sort=price")).ShouldBe(["velvet", "linen", "silk"]);
        Found(await Html("/shop?sort=price-desc")).ShouldBe(["silk", "linen", "velvet"]);
        Found(await Html("/shop?max=150000")).ShouldBe(["velvet"]);
        Found(await Html("/shop?min=150000&sort=price")).ShouldBe(["linen", "silk"]);

        var sale = await Html("/shop?sale=1");
        Found(sale).ShouldBe(["velvet"]);
        sale.ShouldContain("<h1>تخفیف‌ها</h1>");
        sale.ShouldContain("content=\"noindex\"");
        Regex.Match(sale, "class=\"sale-link\"[^>]*>").Value.ShouldContain("aria-current=\"page\"");
        Found(await Html("/shop/c/curtain?sale=1")).ShouldBe(["velvet"]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-45")]
    [Trait("Feature", "F-SEO-02")]
    public async Task Sale_SearchEnginesSeeBothPrices()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        NextNoon();
        await Discount(i => (i.Percent, i.EndDate) = ("20", JalaliDate.Format(Today)));

        var offer = Data(await Html("/shop/p/velvet")).Single(d => Text(d, "@type") == "Product").GetProperty("offers");

        offer.GetProperty("price").GetDecimal().ShouldBe(1_480_000);
        DateTimeOffset.Parse(Text(offer, "priceValidUntil")!, System.Globalization.CultureInfo.InvariantCulture)
            .ShouldBe(TehranTime.StartOf(Today.AddDays(1)));
        var prices = offer.GetProperty("priceSpecification").EnumerateArray().ToList();
        prices.Select(p => p.GetProperty("price").GetDecimal()).ShouldBe([1_480_000, 1_850_000]);
        prices[0].TryGetProperty("priceType", out _).ShouldBeFalse();
        Text(prices[1], "priceType").ShouldBe("https://schema.org/StrikethroughPrice");
    }

    [Fact]
    [Trait("Feature", "F-SHP-45")]
    public async Task Sale_BeginsAndEndsAtItsMoment()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        NextNoon();
        await Discount(i => (i.Percent, i.StartDate, i.StartTime, i.EndDate) = ("20", JalaliDate.Format(Today), "18", JalaliDate.Format(Today)));
        async Task<bool> IsOn() => (await Html("/shop/p/velvet")).Contains("<del>", StringComparison.Ordinal);

        (await IsOn()).ShouldBeFalse();
        site.Clock.Advance(TehranTime.StartOf(Today).AddHours(18) - site.Clock.GetUtcNow() - TimeSpan.FromSeconds(1));
        (await IsOn()).ShouldBeFalse();
        site.Clock.Advance(TimeSpan.FromSeconds(1));
        (await IsOn()).ShouldBeTrue();
        site.Clock.Advance(TimeSpan.FromHours(6) - TimeSpan.FromSeconds(1));
        (await IsOn()).ShouldBeTrue();
        site.Clock.Advance(TimeSpan.FromSeconds(1));
        (await IsOn()).ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-SHP-45")]
    [Trait("Feature", "F-PUB-04")]
    public async Task Sale_KeptPageDoesNotOutliveIt()
    {
        await UseCachedShop();
        var discount = await Discount(i => i.Percent = "20");

        // This client has the real clock, so the end is near and not at midnight.
        var end = DateTimeOffset.UtcNow.AddSeconds(8);
        await Change(db => db.Set<Discount>().Where(d => d.Id == discount).ExecuteUpdateAsync(s => s.SetProperty(d => d.EndsAt, end), Ct));
        await NextPoll();
        foreach (var path in new[] { "/", "/shop?sale=1", "/shop/p/velvet" })
        {
            var kept = await _client.GetAsync(_address + path, Ct);
            (await kept.Content.ReadAsStringAsync(Ct)).ShouldContain("<del>", customMessage: path);
            Tag(await _client.GetAsync(_address + path, Ct)).ShouldBe(Tag(kept), path);
        }

        await Task.Delay(end - DateTimeOffset.UtcNow + TimeSpan.FromSeconds(1), Ct);
        foreach (var path in new[] { "/", "/shop", "/shop/p/velvet" })
        {
            (await Html(path)).ShouldNotContain("<del>", customMessage: path);
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-46")]
    public async Task Tiers_MoreIsCheaper_WithFormsOnly()
    {
        var variant = await AddOrderable();
        await Discount(i => (i.Kind, i.Tiers) = (DiscountKind.Quantity, [new() { From = "3", Percent = "10" }, new() { From = "۵", Percent = "20" }, new() { From = "50", Percent = "30" }]));

        var product = await Html("/shop/p/velvet");
        product.ShouldContain("هرچه بیشتر، ارزان‌تر");
        product.ShouldContain("data-tiers=\"3:166000;5:148000;50:129000\"");
        product.ShouldContain("data-price=\"185000\" data-min=");
        product.ShouldNotContain("price--sale");
        (await Html("/shop")).ShouldContain("sale-badge--soft");

        var cart = await Read("/cart", $"{variant:N}-2");
        cart.ShouldContain("<strong>۳۷۰٬۰۰۰ تومان</strong>");
        cart.ShouldContain("با ۱ متر دیگر، هر متر ۱۶۶٬۰۰۰ تومان می‌شود.");
        cart = await Read("/cart", $"{variant:N}-5");
        cart.ShouldContain("<strong>۷۴۰٬۰۰۰ تومان</strong>");
        cart.ShouldNotContain("دیگر، هر متر", customMessage: "there are only ten metres");

        IsAtGateway(await SendCheckout(await OpenCheckout($"{variant:N}-5"), $"{variant:N}-5")).ShouldBeTrue();
        var line = await Lines(l => l);
        (line[0].ListPriceRial, line[0].UnitPriceRial, line[0].LineTotalRial).ShouldBe((1_850_000, 1_480_000, 7_400_000));
        line[0].DiscountId.ShouldNotBeNull();
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public async Task Code_FromTheCartToTheOrder()
    {
        var variant = await AddOrderable();
        var cart = $"{variant:N}-2";
        (await Read("/cart", cart)).ShouldNotContain("name=\"code\"", customMessage: "nobody looks for a code that is not there");
        var code = await Code("YALDA", i => (i.Percent, i.MaxAmountToman) = ("10", "30000"));
        (await Read("/cart", cart)).ShouldContain("name=\"code\"");

        var buyer = NewBuyer();
        (await buyer.Post("/cart?handler=Update", [($"quantities[{variant:N}]", "2"), ("code", " yal da ")], cart)).ShouldBeRedirectTo("/cart");
        buyer.Cookies["orak.code"].ShouldNotContain("YALDA");
        var page = await (await buyer.Get("/cart", cart)).Content.ReadAsStringAsync(Ct);
        page.ShouldContain("<bdi>YALDA</bdi>: کد اعمال شد");
        Sums(page).ShouldBe(["قیمت کالاها ۳۷۰٬۰۰۰ تومان", "کد تخفیف YALDA −۳۰٬۰۰۰ تومان", "جمع سبد: ۳۴۰٬۰۰۰ تومان"]);

        var form = Read(await (await buyer.Get("/checkout", cart)).Content.ReadAsStringAsync(Ct));
        form.Html.ShouldContain("data-subtotal=\"340000\"");
        var placed = await buyer.Post("/checkout", Checkout(form), cart);

        IsAtGateway(placed).ShouldBeTrue();
        buyer.Cookies.ShouldNotContainKey("orak.code");
        var order = (await Orders()).Single();
        (order.ItemsTotalRial, order.DiscountRial, order.TotalRial, order.DiscountCode, order.CodeDiscountId)
            .ShouldBe((3_700_000, 300_000, 3_850_000, "YALDA", code));
        (await Payments()).Single().AmountRial.ShouldBe(3_850_000);
        (await Lines(l => l.OrderDiscountRial)).ShouldBe([300_000]);
        var told = await Html($"/order/{order.AccessToken}");
        told.ShouldContain("کد تخفیف YALDA");
        told.ShouldContain("سود شما از این خرید: ۳۰٬۰۰۰ تومان");
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public async Task Code_AtTheCheckout_KeepsWhatWasTypedAndShowsTheNewPriceFirst()
    {
        var variant = await AddOrderable();
        await Code("YALDA", i => i.Percent = "10");
        var cart = $"{variant:N}-2";
        var buyer = NewBuyer();
        var form = await OpenCheckout(cart);

        // Its own button.
        var tried = await buyer.Post("/checkout?handler=Code", Checkout(form, ("code", "WRONG"), ("Input.FullName", "Sara Ahmadi")), cart);
        var html = await tried.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("این کد پیدا نشد.");
        html.ShouldContain("value=\"Sara Ahmadi\"");
        buyer.Cookies.ShouldNotContainKey("orak.code");

        // The button to pay.
        html = await (await buyer.Post("/checkout", Checkout(form, ("code", "YALDA")), cart)).Content.ReadAsStringAsync(Ct);
        html.ShouldContain("کد تخفیف اعمال شد.");
        html.ShouldContain("data-subtotal=\"333000\"");
        (await Orders()).ShouldBeEmpty();
        IsAtGateway(await buyer.Post("/checkout", Checkout(Read(html)), cart)).ShouldBeTrue();
        (await Orders()).Single().TotalRial.ShouldBe(3_780_000);

        // Taken away again.
        await buyer.Post("/checkout?handler=Code", Checkout(form, ("code", "YALDA")), cart);
        buyer.Cookies.ShouldContainKey("orak.code");
        html = await (await buyer.Post("/checkout?handler=Code", Checkout(form, ("dropCode", "true")), cart)).Content.ReadAsStringAsync(Ct);
        html.ShouldContain("data-subtotal=\"370000\"");
        buyer.Cookies.ShouldNotContainKey("orak.code");
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public async Task Code_ThatDoesNotCount_SaysWhy()
    {
        var variant = await AddOrderable();
        var velvet = await ProductId();
        await AddProduct((await Use<ShopCategoryService, Result<IReadOnlyList<ShopCategoryItem>>>(s => s.ListAsync(Ct))).Value[0].Id, "Linen");
        var linen = (await Use<ShopProductService, Result<ShopProductPage>>(s => s.ListAsync(new(), 1, Ct))).Value.Items.Single(p => p.Name == "Linen").Id;
        await Code("LINEN", i => (i.Percent, i.Scope, i.ProductIds) = ("10", DiscountScope.Products, [linen]));
        await Code("LARGE", i => (i.Percent, i.MinGoodsToman) = ("10", "500000"));
        await Code("PAST", i => (i.Percent, i.EndDate) = ("10", "1404/01/01"));
        await Code("OFF", i => (i.Percent, i.IsActive) = ("10", false));
        var cart = $"{variant:N}-2";

        (await Try("NONE")).ShouldBe(("این کد پیدا نشد. حروف و عددهایش را بررسی کنید.", false));
        (await Try("<b>")).ShouldBe(("این کد پیدا نشد. حروف و عددهایش را بررسی کنید.", false));
        (await Try("PAST")).ShouldBe(("زمان استفاده از این کد نیست.", false));
        (await Try("OFF")).ShouldBe(("زمان استفاده از این کد نیست.", false));

        // These wait in the cart until it fits.
        (await Try("LINEN")).ShouldBe(("این کد برای کالاهای این سبد نیست.", true));
        (await Try("LARGE")).ShouldBe(("این کد برای خرید از ۵۰۰٬۰۰۰ تومان به بالا است. ۱۳۰٬۰۰۰ تومان مانده.", true));
        cart = $"{variant:N}-3";
        (await Try("LARGE")).ShouldBe(("کد اعمال شد", true));

        await Discount(i => (i.Percent, i.Scope, i.ProductIds) = ("5", DiscountScope.Products, [velvet]));
        (await Try("LARGE")).ShouldBe(("این کد روی کالای تخفیف‌دار حساب نمی‌شود.", true));

        // Another shop has codes of its own.
        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        cart = $"{await AddOrderable():N}-3";
        (await Try("LARGE")).ShouldBe(("این کد پیدا نشد. حروف و عددهایش را بررسی کنید.", false));

        async Task<(string Text, bool IsKept)> Try(string code)
        {
            var buyer = NewBuyer();
            var answer = await buyer.Post("/cart?handler=Update", [("code", code)], cart);
            var html = answer.StatusCode == HttpStatusCode.OK
                ? await answer.Content.ReadAsStringAsync(Ct)
                : await (await buyer.Get("/cart", cart)).Content.ReadAsStringAsync(Ct);
            html.ShouldNotContain("<b>");
            var text = Regex.Match(html, "id=\"code-error\"[^>]*>(.*?)</p>|</bdi>: (.*?)</span>");
            return (text.Groups[1].Value + text.Groups[2].Value, buyer.Cookies.ContainsKey("orak.code"));
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public async Task Code_WrittenIntoTheCookieByHand_IsNotRead()
    {
        var variant = await AddOrderable();
        await Code("YALDA", i => i.Percent = "10");
        var buyer = NewBuyer();
        buyer.Cookies["orak.code"] = "YALDA";
        (await (await buyer.Get("/cart", $"{variant:N}-2")).Content.ReadAsStringAsync(Ct)).ShouldNotContain("کد اعمال شد");
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public async Task Code_LastUse_GoesToOneOfTwoOrdersAtOnce()
    {
        var velvet = await AddOrderable();
        var linen = await AddColour("Linen");
        var code = await Code("LAST", i => (i.Percent, i.MaxUses) = ("10", "1"));
        var ready = new List<(Visitor Buyer, string Cart, CheckoutForm Form)>();
        foreach (var cart in new[] { $"{velvet:N}-1", $"{linen:N}-1", $"{velvet:N}-2", $"{linen:N}-2" })
        {
            var buyer = NewBuyer();
            await buyer.Post("/cart?handler=Update", [("code", "LAST")], cart);
            ready.Add((buyer, cart, Read(await (await buyer.Get("/checkout", cart)).Content.ReadAsStringAsync(Ct))));
        }

        var answers = await Task.WhenAll(ready.Select(r => r.Buyer.Post("/checkout", Checkout(r.Form), r.Cart)));

        (await Orders()).Single().CodeDiscountId.ShouldBe(code);
        answers.Count(a => a.StatusCode == HttpStatusCode.Redirect).ShouldBe(1);
        foreach (var refused in answers.Where(a => a.StatusCode == HttpStatusCode.OK))
        {
            (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("ظرفیت این کد تمام شده است.");
        }

        ready.Count(r => r.Buyer.Cookies.ContainsKey("orak.code")).ShouldBe(0);
        ((await Stock(velvet)) + (await Stock(linen))).ShouldBe(20 - (await Lines(l => l.Quantity)).Sum(), "a refused order keeps no stock");

        // A use is free again when its order was not paid.
        site.Clock.Advance(TimeSpan.FromHours(3));
        await Reconcile();
        (await Orders()).Single().Status.ShouldBe(OrderStatus.Expired);
        (await PlaceWithCode("LAST", $"{velvet:N}-1", "09120000001")).ShouldBeTrue();
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public async Task Code_LimitsOfABuyer_AreCheckedWithTheNumberOfTheOrder()
    {
        var variant = await AddOrderable();
        var cart = $"{variant:N}-1";
        await Code("ONCE", i => (i.Percent, i.MaxUsesPerBuyer) = ("10", "1"));
        await Code("FIRST", i => (i.Percent, i.IsFirstPurchaseOnly) = ("10", true));
        await Code("SARA", i => (i.Percent, i.BuyerMobile) = ("10", "۰۹۱۲۰۰۰۰۰۰۳"));

        (await PlaceWithCode("ONCE", cart, "09120000001")).ShouldBeTrue();
        (await PlaceWithCode("ONCE", cart, "+989120000001")).ShouldBeFalse();
        (await PlaceWithCode("ONCE", cart, "09120000002")).ShouldBeTrue();
        (await PlaceWithCode("FIRST", cart, "09120000002")).ShouldBeFalse();
        (await PlaceWithCode("FIRST", cart, "09120000004")).ShouldBeTrue();
        (await PlaceWithCode("SARA", cart, "09120000004")).ShouldBeFalse();
        (await PlaceWithCode("SARA", cart, "09120000003")).ShouldBeTrue();
        (await Orders()).Count.ShouldBe(4);
        (await Stock(variant)).ShouldBe(6);
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public async Task CartDiscount_ComesByItselfAndTheBetterOneCounts()
    {
        var variant = await AddOrderable();
        var cartDiscount = await Discount(i => (i.Kind, i.Name, i.Percent, i.MinGoodsToman) = (DiscountKind.Cart, "Large order", "10", "500000"));
        await Code("SMALL", i => i.Percent = "5");
        await Code("BIG", i => i.Percent = "20");
        await Code("POST", i => i.ValueKind = DiscountValueKind.FreeShipping);

        (await Read("/cart", $"{variant:N}-1")).ShouldNotContain("خرید بیشتر");
        (await Read("/cart", $"{variant:N}-2")).ShouldContain("با ۱۳۰٬۰۰۰ تومان خرید بیشتر، ۱۰٪ تخفیف می‌گیرید.");
        var cart = $"{variant:N}-4";
        Sums(await Read("/cart", cart)).ShouldBe(["قیمت کالاها ۷۴۰٬۰۰۰ تومان", "Large order −۷۴٬۰۰۰ تومان", "جمع سبد: ۶۶۶٬۰۰۰ تومان"]);

        (await PlaceWithCode("SMALL", cart, "09120000001")).ShouldBeTrue();
        (await PlaceWithCode("BIG", $"{variant:N}-3", "09120000001")).ShouldBeTrue();
        (await PlaceWithCode("POST", $"{variant:N}-3", "09120000001")).ShouldBeTrue();

        (await Orders()).Select(o => (o.CartDiscountId, o.DiscountCode, o.DiscountRial, o.ShippingPriceRial, o.ShippingDiscountRial, o.TotalRial)).ShouldBe(
            [
                (cartDiscount, null, 740_000, 450_000, 0, 7_110_000),
                (null, "BIG", 1_110_000, 450_000, 0, 4_890_000),
                (cartDiscount, "POST", 555_000, 0, 450_000, 4_995_000),
            ],
            ignoreOrder: true);
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public async Task Discount_ThatEndsWhileTheBuyerTypes_IsNotOrderedAtAnotherPrice()
    {
        var variant = await AddOrderable();
        var sale = await Discount(i => i.Percent = "20");
        var cart = $"{variant:N}-1";
        var form = await OpenCheckout(cart);
        form.Html.ShouldContain("data-subtotal=\"148000\"");
        await Do<DiscountService>(s => s.EndAsync(sale, Ct));

        var answer = await SendCheckout(form, cart);

        var html = await answer.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("data-subtotal=\"185000\"");
        (await Orders()).ShouldBeEmpty();
        IsAtGateway(await SendCheckout(Read(html), cart)).ShouldBeTrue();
    }

    [Fact]
    [Trait("Feature", "F-SHP-49")]
    public async Task Order_WithDiscounts_KeepsThemAndGivesBackWhatWasPaid()
    {
        var variant = await AddOrderable();
        NextNoon();
        var sale = await Discount(i => i.Percent = "20");
        await Code("ALSO", i => (i.Percent, i.IncludesDiscounted) = ("10", true));
        (await PlaceWithCode("ALSO", $"{variant:N}-2", "09120000001")).ShouldBeTrue();
        var order = (await Orders()).Single();
        order.TotalRial.ShouldBe(2_664_000 + 450_000);
        Gateway.Decide((await Payments()).Single().GatewayReference!, PaymentOutcome.Succeeded);
        await Return((await Payments()).Single().GatewayReference!);

        // What the shop does later does not change it.
        await Do<DiscountService>(s => s.EndAsync(sale, Ct));
        await EditProduct(p => p.PriceToman = "999000");
        var file = (await Handle(s => s.GetAsync(order.Id, Ct))).Value.Details;
        (file.ListTotalToman, file.ItemsTotalToman, file.DiscountToman, file.TotalToman, file.SavedToman).ShouldBe((370_000, 296_000, 29_600, 311_400, 103_600));

        var sales = (await Sales(OnlyToday)).Value;
        sales.Buckets.Sum(b => b.SalesToman).ShouldBe(266_400);
        var report = (await Use<DiscountsReportService, Result<DiscountsReport>>(s => s.GetAsync(OnlyToday, Ct))).Value;
        (report.Orders, report.DiscountedOrders, report.GivenToman).ShouldBe((1, 1, 103_600));
        report.Items.Select(i => (i.Code, i.Orders, i.SalesToman, i.GivenToman))
            .ShouldBe([("ALSO", 1, 266_400, 29_600), (null, 1, 266_400, 74_000)], ignoreOrder: true);
        var exported = (await Use<ShopExportService, Result<IReadOnlyList<ExportedOrder>>>(s => s.ListOrdersAsync(new(), Ct))).Value.Single();
        (exported.GoodsToman, exported.DiscountToman, exported.DiscountName).ShouldBe((296_000, 29_600, "ALSO"));

        await Advance(order.Id, OrderStatus.Preparing);
        await Advance(order.Id, OrderStatus.Shipped, "123456");
        await Advance(order.Id, OrderStatus.Delivered);
        var back = (await Returns(s => s.StartAsync(order.Id, Ct))).Value.Input;
        back.Reason = OrderReturnReason.Defective;
        (back.Lines[0].Quantity, back.Lines[0].AmountToman) = ("2", "266500");
        (await Returns(s => s.CreateAsync(order.Id, back, Ct))).Error.ShouldNotBeNull("more than was paid for it");
        back.Lines[0].AmountToman = "266400";
        (await Returns(s => s.CreateAsync(order.Id, back, Ct))).Error.ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-SHP-49")]
    [Trait("Feature", "F-SHP-26")]
    public async Task ManualOrder_WithoutAPrice_TakesThatOfTheSite()
    {
        var variant = await AddOrderable();
        await Discount(i => (i.Kind, i.Tiers) = (DiscountKind.Quantity, [new() { From = "2", Percent = "10" }]));
        (await Manual(s => s.PlaceAsync(
            Guid.CreateVersion7(),
            new()
            {
                Source = OrderSource.InStore,
                PaymentMethod = ManualPaymentMethod.Cash,
                Lines = [new() { VariantId = variant, Quantity = "2" }, new() { VariantId = variant, Quantity = "1" }, new() { VariantId = variant, Quantity = "3", PriceToman = "100000" }],
            },
            Ct))).Error.ShouldBeNull();

        (await Lines(l => new { l.ListPriceRial, l.UnitPriceRial })).Select(l => (l.ListPriceRial, l.UnitPriceRial))
            .ShouldBe([(1_850_000, 1_660_000), (1_850_000, 1_850_000), (1_000_000, 1_000_000)]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-48")]
    public async Task Service_SavesShowsEndsAndDeletes()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        var velvet = await ProductId();
        var input = new DiscountInput
        {
            Kind = DiscountKind.Code,
            Name = "Yalda",
            Code = "yalda",
            ValueKind = DiscountValueKind.Amount,
            AmountToman = "۵۰٬۰۰۰",
            MinGoodsToman = "100000",
            Scope = DiscountScope.Products,
            ProductIds = [velvet, Guid.NewGuid()],
            StartDate = "1405/10/01",
            StartTime = "18:30",
            EndDate = "1470/12/01",
            MaxUses = "100",
            MaxUsesPerBuyer = "2",
            BuyerMobile = "9121234567",
        };
        var id = (await Discounts(s => s.SaveAsync(null, input, Ct))).Value;

        var stored = (await Discounts(s => s.GetAsync(id, Ct))).Value;
        (stored.State, stored.HasOrders).ShouldBe((DiscountState.Live, false));
        (stored.Input.Code, stored.Input.AmountToman, stored.Input.MinGoodsToman, stored.Input.MaxUses, stored.Input.BuyerMobile)
            .ShouldBe(("YALDA", "50000", "100000", "100", "09121234567"));
        stored.Input.ProductIds.ShouldBe([velvet], "the other one does not exist");
        (stored.Input.StartDate, stored.Input.StartTime, stored.Input.EndDate, stored.Input.EndTime).ShouldBe(("۱۴۰۵/۱۰/۰۱", "18:30", "۱۴۷۰/۱۲/۰۱", null));
        var item = (await Discounts(s => s.ListAsync(Ct))).Value.Single();
        (item.Value, item.TargetNames.Single(), item.Orders).ShouldBe((50_000, "Velvet", 0));

        // Saved again as it was read, it is the same; the kind never changes.
        stored.Input.Kind = DiscountKind.ProductSale;
        (await Discounts(s => s.SaveAsync(id, stored.Input, Ct))).Error.ShouldBeNull();
        (await Discounts(s => s.GetAsync(id, Ct))).Value.Input.Kind.ShouldBe(DiscountKind.Code);
        (await Discounts(s => s.SaveAsync(null, input, Ct))).Error!.Details!["field"].ShouldBe(nameof(input.Code), "the code is taken");

        (await Discounts(s => s.EndAsync(id, Ct))).IsSuccess.ShouldBeTrue();
        (await Discounts(s => s.GetAsync(id, Ct))).Value.State.ShouldBe(DiscountState.Ended);
        (await Discounts(s => s.DeleteAsync(id, Ct))).IsSuccess.ShouldBeTrue();
        (await Discounts(s => s.GetAsync(id, Ct))).Error!.Code.ShouldBe("shop.discount.not_found");
        (await Audits("Discount.Saved"), await Audits("Discount.Ended"), await Audits("Discount.Deleted")).ShouldBe((2, 1, 1));

        // The steps take the place of the old ones.
        var tiers = await Discount(i => (i.Kind, i.Tiers) = (DiscountKind.Quantity, [new() { From = "3", Percent = "10" }, new() { From = "5", Percent = "20" }]));
        input = (await Discounts(s => s.GetAsync(tiers, Ct))).Value.Input;
        input.Tiers = [new() { From = "3", Percent = "15" }, new() { From = "10", Percent = "20" }];
        (await Discounts(s => s.SaveAsync(tiers, input, Ct))).Error.ShouldBeNull();
        (await Discounts(s => s.GetAsync(tiers, Ct))).Value.Input.Tiers.Where(t => t.From is not null).Select(t => (t.From, t.Percent))
            .ShouldBe([("3", "15"), ("10", "20")]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-48")]
    public async Task Service_UsedDiscount_CanOnlyBeEnded()
    {
        var variant = await AddOrderable();
        var sale = await Discount(i => i.Percent = "20");
        var form = await OpenCheckout($"{variant:N}-1");
        IsAtGateway(await SendCheckout(form, $"{variant:N}-1")).ShouldBeTrue();

        (await Discounts(s => s.DeleteAsync(sale, Ct))).Error!.Code.ShouldBe("shop.discount.used");
        (await Discounts(s => s.GetAsync(sale, Ct))).Value.HasOrders.ShouldBeTrue();
        (await Discounts(s => s.EndAsync(sale, Ct))).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Feature", "F-SHP-48")]
    public async Task Service_Preview_ShowsARealProductBeforeAnythingIsStored()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Velvet");
        await AddProduct(category, "Button", p => p.PriceToman = "1000");
        async Task<DiscountPreview?> Preview(Action<DiscountInput> change)
        {
            var input = new DiscountInput();
            change(input);
            return (await Discounts(s => s.PreviewAsync(input, Ct))).Value;
        }

        (await Preview(_ => { })).ShouldBeNull();
        var sale = (await Preview(i => (i.ValueKind, i.AmountToman) = (DiscountValueKind.Amount, "5000")))!;
        (sale.ProductCount, sale.ReducedCount, sale.ProductName, sale.Price!.Toman).ShouldBe((2, 1, "Velvet", 180_000));
        var code = (await Preview(i => (i.Kind, i.Percent, i.MaxAmountToman) = (DiscountKind.Code, "10", "50000")))!;
        (code.GoodsToman, code.AmountToman, code.Price).ShouldBe((1_000_000, 50_000, null));
        (await Discounts(s => s.ListAsync(Ct))).Value.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Feature", "F-SHP-48")]
    public async Task Service_EditorAndAnotherShop_GetNothing()
    {
        var id = await Discount(i => i.Percent = "20");
        await AsEditor(async () =>
        {
            string[] codes =
            [
                (await Discounts(s => s.ListAsync(Ct))).Error!.Code, (await Discounts(s => s.GetAsync(id, Ct))).Error!.Code,
                (await Discounts(s => s.ListChoicesAsync(Ct))).Error!.Code, (await Discounts(s => s.PreviewAsync(new(), Ct))).Error!.Code,
                (await Discounts(s => s.SaveAsync(null, new(), Ct))).Error!.Code, (await Discounts(s => s.EndAsync(id, Ct))).Error!.Code,
                (await Discounts(s => s.DeleteAsync(id, Ct))).Error!.Code,
                (await Use<DiscountsReportService, Result<DiscountsReport>>(s => s.GetAsync(OnlyToday, Ct))).Error!.Code,
            ];
            codes.Distinct().ShouldHaveSingleItem().ShouldContain("denied");
        });

        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Discounts(s => s.ListAsync(Ct))).Value.ShouldBeEmpty();
        (await Discounts(s => s.GetAsync(id, Ct))).Error!.Code.ShouldBe("shop.discount.not_found");
        (await Discounts(s => s.EndAsync(id, Ct))).Error!.Code.ShouldBe("shop.discount.not_found");
        (await Discounts(s => s.SaveAsync(id, new() { Name = "x", Percent = "1" }, Ct))).Error!.Code.ShouldBe("shop.discount.not_found");
    }

    [Fact]
    [Trait("Feature", "F-SHP-47")]
    public async Task Code_TriedTooOften_IsNotLookedAt()
    {
        var variant = await AddOrderable();
        await Code("YALDA", i => i.Percent = "10");
        await using var app = site.App.WithWebHostBuilder(b => b.UseSetting("RateLimits:CodePerMinutePerIp", "2"));
        _client = app.CreateClient(new() { AllowAutoRedirect = false, HandleCookies = false });
        var cart = $"{variant:N}-1";
        var buyer = NewBuyer();
        await buyer.Post("/cart?handler=Update", [("code", "A1B2")], cart);
        await buyer.Post("/checkout?handler=Code", [("code", "A1B3")], cart);

        var third = await buyer.Post("/cart?handler=Update", [("code", "YALDA")], cart);
        (await third.Content.ReadAsStringAsync(Ct)).ShouldContain("چند کد را پشت سر هم امتحان کردید.");
        buyer.Cookies.ShouldNotContainKey("orak.code");

        // What has nothing to do with a code goes on.
        (await buyer.Post("/cart?handler=Update", [($"quantities[{variant:N}]", "2")], cart)).ShouldBeRedirectTo("/cart");
    }

    /// <summary>The rows of the prices as they are read.</summary>
    private static List<string> Sums(string html) =>
    [
        .. Regex.Matches(html, "<dt>(.*?)</dt>\\s*<dd>(.*?)</dd>", RegexOptions.Singleline)
            .Select(m => Regex.Replace($"{m.Groups[1].Value} {m.Groups[2].Value}", "<[^>]+>", string.Empty)),
    ];

    private Task<T> Discounts<T>(Func<DiscountService, Task<T>> action) => Use(action);

    /// <summary>A sale, unless it is changed.</summary>
    private async Task<Guid> Discount(Action<DiscountInput> change)
    {
        var input = new DiscountInput { Name = "Discount" };
        change(input);
        var saved = await Discounts(s => s.SaveAsync(null, input, Ct));
        saved.Error.ShouldBeNull();
        return saved.Value;
    }

    private Task<Guid> Code(string code, Action<DiscountInput> change) => Discount(i =>
    {
        (i.Kind, i.Code) = (DiscountKind.Code, code);
        change(i);
    });

    /// <returns>Whether it was ordered with this code in the field of the cart.</returns>
    private async Task<bool> PlaceWithCode(string code, string cart, string mobile)
    {
        var buyer = NewBuyer();
        (await buyer.Post("/cart?handler=Update", [("code", code)], cart)).ShouldBeRedirectTo("/cart");
        var form = Read(await (await buyer.Get("/checkout", cart)).Content.ReadAsStringAsync(Ct));
        var answer = await buyer.Post("/checkout", Checkout(form, ("Input.Mobile", mobile)), cart);
        if (answer.StatusCode == HttpStatusCode.Redirect)
        {
            return IsAtGateway(answer);
        }

        (await answer.Content.ReadAsStringAsync(Ct)).ShouldContain("این کد با این شماره موبایل قابل استفاده نیست.");
        return false;
    }

    private async Task<List<T>> Lines<T>(Func<OrderLine, T> select)
    {
        var lines = new List<OrderLine>();
        await Change(async db => lines = await db.Set<OrderLine>().AsNoTracking().OrderBy(l => l.LineNumber).ToListAsync(Ct));
        return [.. lines.Select(select)];
    }
}
