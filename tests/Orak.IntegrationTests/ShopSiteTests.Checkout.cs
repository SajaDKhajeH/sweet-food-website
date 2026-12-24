using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

/// <summary>From the cart to the order.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-06")]
    public async Task Checkout_MakesAnOrderWithItsPricesAndTakesTheStock()
    {
        var velvet = await AddOrderable();
        var cart = $"{velvet:N}-2.5";
        var form = await OpenCheckout(cart);
        form.Html.ShouldContain("content=\"noindex\"");
        form.Html.ShouldNotContain(" style=");
        form.Html.ShouldContain("۴۶۲٬۵۰۰ تومان");

        var placed = await SendCheckout(form, cart, ("Input.Mobile", "+۹۸ ۹۱۲ ۱۲۳ ۴۵۶۷"), ("Input.PostalCode", "۱۲۳۴۵-۶۷۸۹۰"));

        placed.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Cookie(placed).ShouldBeEmpty();
        var order = (await Orders()).ShouldHaveSingleItem();
        IsAtGateway(placed).ShouldBeTrue();
        order.AccessToken.ShouldMatch("^[0-9a-f]{32}$");
        order.ReferenceCode.ShouldMatch("^SH-[0-9]{6}-[2-9A-Z]{4}$");
        (order.Status, order.Mobile, order.PostalCode, order.BuyerNote)
            .ShouldBe((OrderStatus.PendingPayment, "09121234567", "1234567890", null));
        (order.ItemsTotalRial, order.ShippingPriceRial, order.TotalRial).ShouldBe((4_625_000, 450_000, 5_075_000));
        (order.ShippingMethodName, order.IsShippingPaidToCarrier).ShouldBe(("Post", false));
        order.ReservedUntil.ShouldBe(site.Clock.GetUtcNow() + CheckoutService.ReservationTime, TimeSpan.FromSeconds(1));
        order.IpHash.ShouldNotBeNull().ShouldNotContain("203.0.113.5");
        var line = order.Lines.ShouldHaveSingleItem();
        (line.VariantId, line.ProductName, line.UnitPriceRial, line.Quantity, line.LineTotalRial, line.LineNumber)
            .ShouldBe((velvet, "Velvet", 1_850_000m, 2.5m, 4_625_000m, 1));
        (await Stock(velvet)).ShouldBe(7.5m);

        // The buyer sees it by the link alone; others see nothing.
        var page = await Get($"/order/{order.AccessToken}", null);
        page.Headers.CacheControl!.NoStore.ShouldBeTrue();
        page.Headers.GetValues("Referrer-Policy").ShouldBe(["strict-origin"]);
        var html = await page.Content.ReadAsStringAsync(Ct);
        html.ShouldContain(order.ReferenceCode);
        html.ShouldContain("در انتظار پرداخت");
        html.ShouldContain("۵۰۷٬۵۰۰ تومان");
        html.ShouldContain("content=\"noindex\"");
        html.ShouldNotContain("09121234567");
        html.ShouldNotContain("۰۹۱۲۱۲۳۴۵۶۷");
        (await Status($"/order/{new string('0', 32)}")).ShouldBe(HttpStatusCode.NotFound);
        (await Status("/order/x")).ShouldBe(HttpStatusCode.NotFound);
        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        (await Status($"/order/{order.AccessToken}")).ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-SHP-06")]
    public async Task Checkout_WrongFields_AreAllNamedAndKeepWhatWasTyped()
    {
        var cart = $"{await AddOrderable():N}-1";
        var form = await OpenCheckout(cart);

        var response = await SendCheckout(
            form,
            cart,
            ("Input.FullName", " "),
            ("Input.Mobile", "0912"),
            ("Input.City", "<b>Rasht"),
            ("Input.Address", new string('x', 501)),
            ("Input.PostalCode", "123456789"),
            ("Input.ShippingMethodId", $"{Guid.CreateVersion7()}"),
            ("Input.AcceptsTerms", "false"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync(Ct);
        foreach (var message in new[]
        {
            "این قسمت را پر کنید.", "شماره موبایل را کامل وارد کنید", "کد پستی باید ۱۰ رقم باشد.",
            "یک روش ارسال انتخاب کنید.", "باید قوانین فروشگاه را بپذیرید",
        })
        {
            html.ShouldContain(message);
        }

        Regex.Count(html, "class=\"field__error\"").ShouldBe(6);
        html.ShouldContain("value=\"&lt;b&gt;Rasht\"");
        (await Orders()).ShouldBeEmpty();

        // The same form can be corrected and sent again.
        (await SendCheckout(form, cart)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    [Trait("Feature", "F-SHP-06")]
    public async Task Checkout_SentTwice_MakesOneOrder()
    {
        var velvet = await AddOrderable();
        var cart = $"{velvet:N}-6";
        var form = await OpenCheckout(cart);

        var together = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => SendCheckout(form, cart)));
        var later = await SendCheckout(form, string.Empty);

        (await Orders()).ShouldHaveSingleItem();
        together.Append(later).ShouldAllBe(r => IsAtGateway(r));
        (await Stock(velvet)).ShouldBe(4);
    }

    [Fact]
    [Trait("Feature", "F-SHP-06")]
    public async Task Checkout_TwoBuyersOfTheLastStock_ExactlyOneGetsIt()
    {
        var velvet = await AddOrderable();
        var linen = await AddColour("Linen");

        // In opposite sequence, so that locks would cross if the variants were taken as they come.
        string[] carts = [$"{velvet:N}-6_{linen:N}-6", $"{linen:N}-6_{velvet:N}-6"];
        for (var round = 1; round <= 5; round++)
        {
            await Change(db => db.Set<ShopProductVariant>().ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, 10m), Ct));
            var forms = new[] { await OpenCheckout(carts[0]), await OpenCheckout(carts[1]) };

            var responses = await Task.WhenAll(SendCheckout(forms[0], carts[0]), SendCheckout(forms[1], carts[1]));

            responses.Count(r => r.Headers.Location!.OriginalString == "/cart").ShouldBe(1);
            responses.Count(IsAtGateway).ShouldBe(1);
            (await Orders()).Count.ShouldBe(round);
            (await Stock(velvet), await Stock(linen)).ShouldBe((4, 4));
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-06")]
    public async Task Checkout_ChangedPrice_IsConfirmedFirst()
    {
        var cart = $"{await AddOrderable():N}-1";
        var form = await OpenCheckout(cart);
        await Change(db => db.Set<ShopProduct>().ExecuteUpdateAsync(s => s.SetProperty(p => p.UnitPriceRial, 2_000_000m), Ct));

        var changed = await SendCheckout(form, cart);

        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        form = Read(await changed.Content.ReadAsStringAsync(Ct));
        form.Html.ShouldContain("تغییر کرده است");
        form.Html.ShouldContain("۲۰۰٬۰۰۰ تومان");
        form.Html.ShouldContain("value=\"Sara\"");
        (await Orders()).ShouldBeEmpty();

        // The price of the shipping counts as well.
        await Change(db => db.Set<ShippingMethod>().ExecuteUpdateAsync(s => s.SetProperty(m => m.PriceRial, 0m), Ct));
        form = Read(await (await SendCheckout(form, cart)).Content.ReadAsStringAsync(Ct));
        form.Html.ShouldContain("تغییر کرده است");

        (await SendCheckout(form, cart)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await Orders()).ShouldHaveSingleItem().TotalRial.ShouldBe(2_000_000);
    }

    [Fact]
    [Trait("Feature", "F-SHP-06")]
    public async Task Checkout_WhatCannotBeBought_LeadsBackToTheCart()
    {
        var velvet = await AddOrderable();
        foreach (var cart in new[] { null, $"{velvet:N}-11", $"{velvet:N}-1_{Guid.CreateVersion7():N}-1" })
        {
            (await Get("/checkout", cart)).Headers.Location?.OriginalString.ShouldBe("/cart", cart);
        }

        // Sold out while the buyer was typing.
        var form = await OpenCheckout($"{velvet:N}-10");
        await Change(db => db.Set<ShopProductVariant>().ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, 9m), Ct));
        (await SendCheckout(form, $"{velvet:N}-10")).Headers.Location!.OriginalString.ShouldBe("/cart");
        (await Orders()).ShouldBeEmpty();

        await Change(db => db.Set<ShopSettings>().ExecuteUpdateAsync(s => s.SetProperty(x => x.IsOnlineOrderingEnabled, false), Ct));
        (await Get("/checkout", $"{velvet:N}-1")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendCheckout(form, $"{velvet:N}-1")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-SHP-06")]
    public async Task Checkout_WithoutAValidToken_ShowsTheFormAgain()
    {
        var velvet = await AddOrderable();
        var cart = $"{velvet:N}-1";
        var old = await OpenCheckout(cart);
        site.Clock.Advance(TimeSpan.FromMinutes(121));
        var (address, tenant) = (_address, _tenant);
        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        var foreign = await OpenCheckout($"{await AddOrderable():N}-1");
        (_address, _tenant) = (address, tenant);

        foreach (var token in new[] { old.Token, foreign.Token, "x", string.Empty })
        {
            var response = await SendCheckout(old with { Token = token }, cart);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            var again = Read(await response.Content.ReadAsStringAsync(Ct));
            again.Html.ShouldContain("مدت زیادی باز مانده بود");
            again.Html.ShouldContain("value=\"Sara\"");
            again.Token.ShouldNotBe(token);
        }

        (await Orders()).ShouldBeEmpty();
        (await SendCheckout(old, cart, origin: "https://evil.example")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Feature", "F-SHP-06")]
    public async Task Checkout_IsLimitedPerAddress_ForSendingOnly()
    {
        await using var app = WebHosts.Host<PublicHost>(
            site.ConnectionString, configure: builder => builder.UseSetting("RateLimits:CheckoutPerMinutePerIp", "2"));
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cart = $"{await AddOrderable():N}-1";

        async Task<HttpStatusCode> Try(HttpMethod method)
        {
            using var request = new HttpRequestMessage(method, $"{_address}/checkout");
            request.Headers.Add("Cookie", $"orak.cart={cart}");
            request.Headers.Add("Origin", _address);
            request.Content = method == HttpMethod.Post ? new FormUrlEncodedContent([]) : null;
            return (await client.SendAsync(request, Ct)).StatusCode;
        }

        (await Try(HttpMethod.Post)).ShouldBe(HttpStatusCode.OK);
        (await Try(HttpMethod.Post)).ShouldBe(HttpStatusCode.OK);
        (await Try(HttpMethod.Post)).ShouldBe(HttpStatusCode.TooManyRequests);
        (await Try(HttpMethod.Get)).ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [Trait("Feature", "F-SHP-06")]
    [InlineData("RateLimits:UnpaidOrdersPerMobile", "09121234567")]
    [InlineData("RateLimits:UnpaidOrdersPerIp", "09121234568")]
    public async Task Checkout_WhileUnpaidOrdersHoldStock_IsRefusedUntilTheyEnd(string limit, string mobile)
    {
        await using var app = site.App.WithWebHostBuilder(builder => builder.UseSetting(limit, "1"));
        _client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        var variant = await AddOrderable();
        var cart = $"{variant:N}-1";
        Task<HttpResponseMessage> Try(CheckoutForm form, string number) =>
            SendCheckout(form, cart, ("Input.Mobile", number));

        var first = await OpenCheckout(cart);
        IsAtGateway(await Try(first, "09121234567")).ShouldBeTrue();
        var refused = await Try(await OpenCheckout(cart), mobile);
        refused.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("چند سفارش پرداخت‌نشده از شما ثبت شده است");
        (await Stock(variant)).ShouldBe(9);

        // The same form again is the same order, not one more.
        (await Try(first, "09121234567")).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        site.Clock.Advance(TimeSpan.FromMinutes(31));
        IsAtGateway(await Try(await OpenCheckout(cart), mobile)).ShouldBeTrue();
    }

    [Fact]
    [Trait("Feature", "F-SHP-08")]
    public async Task ReturnFromTheGateway_IsLimitedPerAddress()
    {
        await using var app = site.App.WithWebHostBuilder(b => b.UseSetting("RateLimits:CheckoutPerMinutePerIp", "2"));
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        async Task<HttpStatusCode> Try() =>
            (await client.GetAsync($"{_address}/checkout/return?reference=none", Ct)).StatusCode;

        (await Try()).ShouldBe(HttpStatusCode.NotFound);
        (await Try()).ShouldBe(HttpStatusCode.NotFound);
        (await Try()).ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    [Trait("Feature", "F-SHP-06")]
    [Trait("Feature", "F-SHP-02")]
    public async Task Ordered_ProductAndColour_CannotBeDeleted()
    {
        var velvet = await AddOrderable();
        var cart = $"{velvet:N}-1";
        (await SendCheckout(await OpenCheckout(cart), cart)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(_tenant);
        var products = scope.ServiceProvider.GetRequiredService<ShopProductService>();
        var id = Guid.Empty;
        await Change(async db => id = await db.Set<ShopProduct>().Select(p => p.Id).SingleAsync(Ct));

        (await products.DeleteAsync(id, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("shop.product.ordered");
        var input = (await products.GetAsync(id, Ct)).Value;
        input.Variants = [new() { ColorName = "Other", Stock = "5" }];
        (await products.SaveAsync(id, input, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("shop.product.variant_ordered");
        (await Stock(velvet)).ShouldBe(9);
    }

    [Fact]
    [Trait("Feature", "F-SHP-06")]
    public async Task Checkout_EndedByTheDatabaseInADeadlock_IsTriedAgain()
    {
        var variants = new[] { await AddOrderable(), await AddColour("Linen") }.Order().ToArray();
        var cart = $"{variants[0]:N}-1_{variants[1]:N}-1";
        var form = await OpenCheckout(cart);
        Task<HttpResponseMessage> sent = null!;

        await Change(async db =>
        {
            async Task Touch(Guid id) => await db.Set<ShopProductVariant>().Where(v => v.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.SortOrder, 5), Ct);
            await using var other = await db.Database.BeginTransactionAsync(Ct);
            await db.Database.ExecuteSqlAsync($"SET DEADLOCK_PRIORITY HIGH", Ct);
            await Touch(variants[1]);
            sent = SendCheckout(form, cart);
            await UntilSomebodyWaits();
            await Touch(variants[0]);
            await other.CommitAsync(Ct);
        });

        IsAtGateway(await sent).ShouldBeTrue();
        (await Orders()).ShouldHaveSingleItem();
        (await Stock(variants[0]), await Stock(variants[1])).ShouldBe((9, 9));
    }

    [Fact]
    [Trait("Feature", "F-SHP-02")]
    [Trait("Feature", "F-SHP-06")]
    public async Task ProductSave_LocksTheColoursInTheSequenceOfTheOrders()
    {
        var id = await AddProduct(await AddCategory("Curtain"), "Velvet", p => p.Variants =
        [
            new() { ColorName = "Red", Stock = "10" }, new() { ColorName = "Blue", Stock = "10" },
        ]);
        var input = await InTenant(s => s.GetRequiredService<ShopProductService>().GetAsync(id, Ct));
        input.Variants = [.. input.Variants.OrderByDescending(v => v.Id)];
        foreach (var variant in input.Variants)
        {
            variant.Stock = "15";
        }

        var (last, first) = (input.Variants[0].Id!.Value, input.Variants[1].Id!.Value);
        Task<Guid> saved = null!;
        await Change(async db =>
        {
            async Task Take(Guid variant) => await db.Set<ShopProductVariant>().Where(v => v.Id == variant)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity - 1), Ct);
            await using var order = await db.Database.BeginTransactionAsync(Ct);
            await Take(first);
            saved = InTenant(s => s.GetRequiredService<ShopProductService>().SaveAsync(id, input, Ct));
            await UntilSomebodyWaits();

            // Would be a deadlock if the other one held one of them.
            await Take(last);
            await db.Set<ShopProduct>().Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.SortOrder, p => p.SortOrder), Ct);
            await order.RollbackAsync(Ct);
        });

        (await saved).ShouldBe(id);
        (await Stock(first), await Stock(last)).ShouldBe((15, 15));
    }

    /// <summary>A shop that takes orders, with one product of 185,000 Toman and 10 metres of it.</summary>
    private async Task<Guid> AddOrderable()
    {
        await EnableOrdering();
        await InTenant(s => s.GetRequiredService<ShippingMethodService>()
            .SaveAsync(null, new ShippingMethodInput { Name = "Post", PriceToman = "45000" }, Ct));
        return await AddColour("Velvet");
    }

    private async Task<Guid> AddColour(string product)
    {
        await AddProduct(await AddCategory($"Category of {product}"), product);
        return await Variant(product.ToLowerInvariant());
    }

    private async Task<CheckoutForm> OpenCheckout(string cart)
    {
        var response = await Get("/checkout", cart);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        return Read(await response.Content.ReadAsStringAsync(Ct));
    }

    private static CheckoutForm Read(string html) => new(
        html,
        Regex.Match(html, "name=\"token\" value=\"([^\"]+)\"").Groups[1].Value,
        Regex.Match(html, "name=\"seen\" value=\"([^\"]+)\"").Groups[1].Value,
        Regex.Match(html, "name=\"Input.ShippingMethodId\" value=\"([^\"]+)\"").Groups[1].Value);

    private Task<HttpResponseMessage> SendCheckout(
        CheckoutForm form, string cart, params (string Name, string Value)[] changes) =>
        SendCheckout(form, cart, _address, changes);

    private Task<HttpResponseMessage> SendCheckout(
        CheckoutForm form, string cart, string origin, params (string Name, string Value)[] changes)
    {
        var fields = new Dictionary<string, string>
        {
            ["token"] = form.Token,
            ["seen"] = form.Seen,
            ["Input.FullName"] = "Sara",
            ["Input.Mobile"] = "09121234567",
            ["Input.Province"] = "Gilan",
            ["Input.City"] = "Rasht",
            ["Input.Address"] = "Street 1",
            ["Input.PostalCode"] = "1234567890",
            ["Input.ShippingMethodId"] = form.Shipping,
            ["Input.Note"] = " ",
            ["Input.AcceptsTerms"] = "true",
        };
        foreach (var (name, value) in changes)
        {
            fields[name] = value;
        }

        var request = new HttpRequestMessage(HttpMethod.Post, $"{_address}/checkout") { Content = new FormUrlEncodedContent(fields) };
        request.Headers.Add("Origin", origin);
        request.Headers.Add(RemoteAddressFilter.Header, "203.0.113.5");
        return Send(request, cart);
    }

    private async Task<List<Order>> Orders()
    {
        List<Order> orders = [];
        await Change(async db => orders = await db.Set<Order>().AsNoTracking().Include(o => o.Lines).ToListAsync(Ct));
        return orders;
    }

    private async Task<decimal> Stock(Guid variant)
    {
        var stock = 0m;
        await Change(async db => stock = await db.Set<ShopProductVariant>().Where(v => v.Id == variant)
            .Select(v => v.StockQuantity).SingleAsync(Ct));
        return stock;
    }

    private sealed record CheckoutForm(string Html, string Token, string Seen, string Shipping);
}
