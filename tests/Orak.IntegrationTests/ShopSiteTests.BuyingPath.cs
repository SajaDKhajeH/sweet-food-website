using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

/// <summary>What keeps a buyer from getting lost between a product and its paid order, without JavaScript.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Cart_GoingToTheCheckout_SavesWhatIsTyped()
    {
        var velvet = await AddOrderable();
        var cart = $"{velvet:N}-2";
        (await Read("/cart", cart)).ShouldContain("name=\"checkout\" value=\"true\"");

        var saved = await Post("Update", cart, ($"quantities[{velvet:N}]", "۵"), ("checkout", "true"));

        saved.Headers.Location!.OriginalString.ShouldBe("/checkout");
        Cookie(saved).ShouldBe($"{velvet:N}-5");
        (await OpenCheckout(Cookie(saved))).Html.ShouldContain("۹۲۵٬۰۰۰ تومان");
    }

    // What waiting.js does with it was tried in a browser.
    [Fact]
    [Trait("Feature", "F-CNT-19")]
    public async Task Checkout_SaysWhyThePageIsCoveredWhileTheOrderIsSent()
    {
        var velvet = await AddOrderable();

        var html = (await OpenCheckout($"{velvet:N}-2")).Html;

        Regex.Match(html, "<form class=\"checkout\"[^>]*>").Value.ShouldContain("data-wait=\"در حال ثبت سفارش");
        html.ShouldMatch("<script src=\"/js/waiting.js[^>]*data-text=\"[^\"]+\"");
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Cart_GoingToTheCheckoutWithAWrongQuantity_StaysAndNamesTheLine()
    {
        var (velvet, linen) = (await AddOrderable(), await AddColour("Linen"));
        var cart = $"{velvet:N}-2_{linen:N}-1";

        // Not a number: the page of the cart answers itself. The line does not count, though its old quantity is kept.
        var unreadable = await Post("Update", cart, ($"quantities[{velvet:N}]", "two"), ("checkout", "true"));
        unreadable.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await unreadable.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("این مقدار درست نیست. یک عدد بنویسید، مثلاً ۱.");
        Sums(html).ShouldBe(["جمع سبد: ۱۸۵٬۰۰۰ تومان"]);

        // A number that cannot be bought: the checkout sends it back.
        foreach (var (typed, message) in new[] { ("11", "فقط ۱۰ متر موجود است."), ("2.3", "۲٫۳ متر ممکن نیست. ۲ یا ۲٫۵ متر را انتخاب کنید.") })
        {
            var wrong = await Post("Update", cart, ($"quantities[{velvet:N}]", typed), ("checkout", "true"));
            (await Get(wrong.Headers.Location!.OriginalString, Cookie(wrong))).Headers.Location!.OriginalString.ShouldBe("/cart");
            html = await Read("/cart", Cookie(wrong));
            html.ShouldContain(message);

            // The page goes to that line, and its total is not shown.
            Input(html, $"q-{velvet:N}").ShouldContain("autofocus");
            Input(html, $"q-{linen:N}").ShouldNotContain("autofocus");
            Regex.Count(html, "class=\"cart__total\"[^>]* hidden").ShouldBe(1);
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Cart_AfterAdding_SaysWhatWasAddedAndWhatShippingCosts()
    {
        var velvet = await AddOrderable();
        var added = await Post("Add", null, ("variant", $"{velvet:N}"), ("quantity", "2"));
        var html = await Read(added.Headers.Location!.OriginalString, Cookie(added));
        html.ShouldContain("«Velvet» به سبد خرید اضافه شد.");
        html.ShouldContain("هزینه ارسال در مرحله بعد انتخاب می‌شود، از ۴۵٬۰۰۰ تومان.");

        // An address that somebody made up adds nothing.
        (await Read($"/cart?added={Guid.CreateVersion7():N}", Cookie(added))).ShouldNotContain("به سبد خرید اضافه شد");
        (await Read("/cart?added=x", Cookie(added))).ShouldNotContain("به سبد خرید اضافه شد");

        // Without a price that is known before, none is named.
        await Change(db => db.Set<ShippingMethod>().ExecuteUpdateAsync(
            s => s.SetProperty(m => m.PriceRial, 0m).SetProperty(m => m.IsPaidToCarrier, true), Ct));
        (await Read("/cart", Cookie(added))).ShouldContain("روش ارسال در مرحله بعد انتخاب می‌شود.");
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Product_AnotherColour_KeepsTheTypedQuantity()
    {
        await EnableOrdering();
        await AddProduct(await AddCategory("Curtain"), "Velvet", p => p.Variants =
        [
            new() { ColorName = "Blue", Stock = "10" },
            new() { ColorName = "Red", Stock = "3" },
            new() { ColorName = "Green", Stock = "0" },
        ]);
        var html = await Html("/shop/p/velvet");
        html.ShouldContain(">رنگ: Blue</h2>");

        // The buttons of the colours belong to the form of the quantity, which they send to the product instead of the cart.
        var form = Regex.Match(html, "<form class=\"buy\".*?</form>", RegexOptions.Singleline).Value;
        Regex.Count(form, "<button name=\"color\" value=\"[0-9a-f]{32}\" formmethod=\"get\" formaction=\"/shop/p/velvet#colors\"").ShouldBe(3);

        // Enter in the quantity presses the first button, which must not be a colour.
        Regex.Match(form, "<button [^>]*>").Value.ShouldNotContain("color");

        async Task<string> Choose(string color, string quantity) =>
            await Html($"/shop/p/velvet?variant=x&color={await Variant("velvet", color):N}&quantity={quantity}");

        html = await Choose("Red", "2.5");
        html.ShouldContain(">رنگ: Red</h2>");
        Input(html, "quantity").ShouldContain("value=\"2.5\"");
        html.ShouldNotContain("aria-invalid");

        // There is less of this colour.
        (await Choose("Red", "3.5")).ShouldContain("فقط ۳ متر موجود است.");

        // On the way over a colour that is sold out.
        html = await Choose("Green", "2.5");
        html.ShouldContain("<input type=\"hidden\" name=\"quantity\" value=\"2.5\">");
        html.ShouldNotContain("name=\"variant\"");
        html.ShouldContain("ناموجود");
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Product_GivesTheScriptWhatTheServerChecks()
    {
        await EnableOrdering();
        await AddProduct(await AddCategory("Curtain"), "Velvet", p =>
        {
            p.MinQuantity = "1";
            p.QuantityStep = "0.25";
            p.Variants = [new() { Stock = "3.2" }];
        });

        var html = await Html("/shop/p/velvet");

        html.ShouldContain("data-price=\"185000\" data-min=\"1\" data-step=\"0.25\" data-available=\"3\"");
        html.ShouldContain("data-off-step=\"{0} متر ممکن نیست. {1} متر را انتخاب کنید.\"");
        html.ShouldContain("data-not-enough=\"فقط ۳ متر موجود است.\"");

        // What only works with the script is hidden until it runs.
        Regex.Matches(html, "<button[^>]*data-change[^>]*>").Select(m => m.Value).ShouldAllBe(b => b.EndsWith(" hidden>"));
        Regex.Count(html, "data-change=").ShouldBe(2);
        html.ShouldContain("<div class=\"buy-bar\" data-buy-bar hidden>");
        html.ShouldNotContain(" style=");
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Product_WithOnlineOrdering_StillSaysWhomToAsk()
    {
        await SaveSettings();
        await EnableOrdering();
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        await AddProduct(await AddCategory("Wool"), "Tweed", p => p.Variants = [new() { Stock = "0" }]);

        foreach (var product in new[] { "velvet", "tweed" })
        {
            var html = await Html($"/shop/p/{product}");
            html.ShouldContain("درباره این محصول سؤال دارید؟");
            html.ShouldContain("class=\"button button--quiet\" href=\"tel:09121234567\"");
            html.ShouldContain("href=\"https://wa.me/989121234567\"");
            html.ShouldNotContain("برای سفارش تماس بگیرید");
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Checkout_ShowsTheTotalFromTheStart()
    {
        var velvet = await AddOrderable();
        var cart = $"{velvet:N}-2";

        // The only shipping method is chosen already.
        Total((await OpenCheckout(cart)).Html).ShouldBe("مبلغ کل: ۴۱۵٬۰۰۰ تومان");

        await InTenant(s => s.GetRequiredService<ShippingMethodService>()
            .SaveAsync(null, new ShippingMethodInput { Name = "Carrier", IsPaidToCarrier = true }, Ct));
        var form = await OpenCheckout(cart);
        Total(form.Html).ShouldBe("مبلغ کل: ۳۷۰٬۰۰۰ تومان به‌علاوه هزینه ارسال");
        form.Html.ShouldContain(">ادامه و پرداخت</button>");

        // What was chosen counts when the form comes back.
        var carrier = Regex.Matches(form.Html, "name=\"Input.ShippingMethodId\" value=\"([^\"]+)\"")[1].Groups[1].Value;
        var back = await SendCheckout(form, cart, ("Input.City", string.Empty), ("Input.ShippingMethodId", carrier));
        Total(await back.Content.ReadAsStringAsync(Ct)).ShouldBe("مبلغ کل: ۳۷۰٬۰۰۰ تومان به‌علاوه کرایه ارسال، هنگام تحویل");
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Checkout_ProvinceIsAList_AndErrorsAreGoneToOneByOne()
    {
        var cart = $"{await AddOrderable():N}-1";
        var form = await OpenCheckout(cart);
        Regex.Count(form.Html, "<option value=\"[^\"]+\"").ShouldBe(31);
        form.Html.ShouldNotContain("autofocus");

        async Task<string> Send(params (string, string)[] changes) =>
            await (await SendCheckout(form, cart, changes)).Content.ReadAsStringAsync(Ct);

        // With the letters of an Arabic keyboard.
        var html = await Send(("Input.Province", "گيلان"), ("Input.City", " "), ("Input.PostalCode", "1"), ("Input.AcceptsTerms", "false"));
        html.ShouldContain("<option value=\"گیلان\" selected=\"selected\">");
        Focused(html).ShouldBe("Input.City");
        Focused(await Send(("Input.Province", string.Empty), ("Input.City", " "))).ShouldBe("Input.Province");
        Focused(await Send(("Input.ShippingMethodId", string.Empty), ("Input.AcceptsTerms", "false"))).ShouldBe("Input.ShippingMethodId");
        Focused(await Send(("Input.AcceptsTerms", "false"))).ShouldBe("Input.AcceptsTerms");
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Order_SaysThatItIsPaidAndHowFarItIs()
    {
        var (order, _, _) = await PlacePaidOrder();
        var address = $"/order/{order.AccessToken}";

        var html = await Html(address);
        html.ShouldContain("پرداخت انجام شد و سفارش شما ثبت شد.");
        html.ShouldContain($"<bdi dir=\"ltr\">{order.ReferenceCode}</bdi></strong>");
        Step(html).ShouldBe("پرداخت شده");
        Regex.IsMatch(html, "<li class=\"steps__done\">\\s*<span>ثبت شده</span>").ShouldBeTrue();

        // Nothing is really sent here, so nothing is promised.
        html.ShouldNotContain("پیامک");

        async Task<string> Become(OrderStatus status)
        {
            await Change(db => db.Set<Order>().ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, status), Ct));
            return await Html(address);
        }

        html = await Become(OrderStatus.Shipped);
        Step(html).ShouldBe("ارسال شده");
        Regex.Count(html, "class=\"steps__done\"").ShouldBe(3);
        html.ShouldNotContain("پرداخت انجام شد و");

        // An order that was stopped is on no step.
        (await Become(OrderStatus.Cancelled)).ShouldNotContain("class=\"steps\"");
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task Order_WithRealSms_SaysThatOneComes()
    {
        var (order, _, _) = await PlacePaidOrder();
        await using var app = site.App.WithWebHostBuilder(
            builder => builder.UseSetting("Sms:Provider", "Kavenegar").UseSetting("Sms:ApiKey", "x"));

        var html = await app.CreateClient().GetStringAsync($"{_address}/order/{order.AccessToken}", Ct);

        html.ShouldContain("آن را با پیامک هم برای شما می‌فرستیم.");
    }

    [Fact]
    [Trait("Feature", "F-SHP-16")]
    public async Task TooManyOrders_AreToldTheWayBack()
    {
        await using var app = WebHosts.Host<PublicHost>(
            site.ConnectionString, configure: builder => builder.UseSetting("RateLimits:CheckoutPerMinutePerIp", "1"));
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await AddOrderable();
        var token = new string('a', 32);

        async Task<HttpResponseMessage> Send(string path)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _address + path) { Content = new FormUrlEncodedContent([]) };
            request.Headers.Add("Origin", _address);
            return await client.SendAsync(request, Ct);
        }

        await Send("/checkout");
        var checkout = await Send("/checkout");
        var pay = await Send($"/order/{token}?handler=Pay");

        checkout.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        var html = await checkout.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("<a class=\"button\" href=\"/cart\">برگشت به سبد خرید</a>");
        html.ShouldContain("href=\"/themes/orak-base/theme.css\"");
        pay.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await pay.Content.ReadAsStringAsync(Ct)).ShouldContain($"<a class=\"button\" href=\"/order/{token}\">");
    }

    private static string Input(string html, string id) => Regex.Match(html, $"<input id=\"{id}\"[^>]*>").Value;

    private static string Focused(string html) =>
        Regex.Matches(html, "<[^>]* autofocus[^>]*>").ShouldHaveSingleItem().Value is var element
            ? Regex.Match(element, " name=\"([^\"]+)\"").Groups[1].Value
            : string.Empty;

    private static string Step(string html) => Regex.Match(html, "<li aria-current=\"step\">\\s*<span>(.*?)</span>").Groups[1].Value;

    /// <summary>As read, the same above the form and in the summary.</summary>
    private static string Total(string html) =>
        Regex.Matches(html, "<p class=\"checkout__total\".*?</p>", RegexOptions.Singleline)
            .Select(m => Regex.Replace(m.Value, "<[^>]+>", string.Empty).Trim()).Distinct().ShouldHaveSingleItem();
}
