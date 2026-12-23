using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Time;

namespace Orak.IntegrationTests;

/// <summary>What the pages of an account tell and offer (ACCOUNT-UX-PLAN.md).</summary>
public sealed partial class ShopSiteTests
{
    private const string PostCode = "245680013100000000005678";

    [Fact]
    [Trait("Feature", "F-SHP-38")]
    [Trait("Feature", "F-SHP-39")]
    public async Task Order_SaysWhatComesNext_InTheListAndOnItsPage()
    {
        var (order, reference, _) = await PlaceOrder();
        await EnableLogin();
        var buyer = await SignIn(Mobile);
        async Task Says(string sentence)
        {
            (await buyer.Html("/account")).ShouldContain(sentence);
            (await buyer.Html($"/order/{order.AccessToken}")).ShouldContain(sentence);
        }

        await Says("پرداخت کنید تا کالا برای شما بماند");
        (await buyer.Html("/account")).ShouldContain("دیدن سفارش و پرداخت");

        // The time is over, but nobody has asked the gateway yet: a second payment would be the worst that can happen.
        site.Clock.Advance(TimeSpan.FromMinutes(31));
        await Says("دوباره پرداخت نکنید");
        (await buyer.Html("/account")).ShouldNotContain("دیدن سفارش و پرداخت");
        (await buyer.Html($"/order/{order.AccessToken}")).ShouldNotContain("handler=Pay");

        Gateway.Decide(reference, Orak.Modules.Shop.Payments.PaymentOutcome.Succeeded);
        await Return(reference);
        await Says("در نوبت آماده‌سازی است");

        var paid = Day();
        site.Clock.Advance(TimeSpan.FromDays(1));
        await Advance(order.Id, OrderStatus.Preparing);
        await Says("برای ارسال آماده می‌کند");

        site.Clock.Advance(TimeSpan.FromDays(1));
        var shipped = Day();
        await Advance(order.Id, OrderStatus.Shipped, PostCode);
        buyer = await SignIn(Mobile);
        await Says($"{shipped} فرستاده شد.");
        await Says($"data-copy=\"{PostCode}\"");
        await Says("href=\"https://tracking.post.ir/\"");

        site.Clock.Advance(TimeSpan.FromDays(1));
        await Advance(order.Id, OrderStatus.Delivered);
        await Says($"{Day()} تحویل شد.");
        (await buyer.Html("/account")).ShouldNotContain(PostCode);

        // Every step has its day.
        var html = await buyer.Html($"/order/{order.AccessToken}");
        var days = Regex.Matches(html, "steps__time\">(.*?)</span>").Select(m => m.Groups[1].Value).ToList();
        (days.Count, days[1], days[3], days[4]).ShouldBe((5, paid, shipped, Day()));
    }

    [Fact]
    [Trait("Feature", "F-SHP-39")]
    public async Task Order_TellsNothingOfTheInnerHistory()
    {
        var (order, _, _) = await PlacePaidOrder();
        await EnableLogin();
        var buyer = await SignIn(Mobile);
        (await Handle(s => s.AddNoteAsync(order.Id, "difficult buyer", Ct))).IsSuccess.ShouldBeTrue();
        (await Handle(s => s.CancelAsync(order.Id, OrderCancelReason.OutOfStock, Ct))).IsSuccess.ShouldBeTrue();

        foreach (var path in new[] { "/account", $"/order/{order.AccessToken}" })
        {
            var html = await buyer.Html(path);
            html.ShouldContain($"این سفارش {Day()} لغو شد.");
            html.ShouldContain("۲۳۰٬۰۰۰ تومان از این سفارش باید به شما برگردد");
            html.ShouldNotContain("difficult buyer");
            html.ShouldNotContain("موجود");
        }

        var payment = (await Payments()).Single();
        (await Handle(s => s.RecordRefundAsync(payment.Id, "987", null, Ct))).IsSuccess.ShouldBeTrue();
        (await buyer.Html("/account")).ShouldContain("۲۳۰٬۰۰۰ تومان از این سفارش به شما برگردانده شده است");
    }

    [Fact]
    [Trait("Feature", "F-SHP-38")]
    [Trait("Feature", "F-SHP-39")]
    public async Task Order_ShowsThePictureOfTheColour_AndLeadsToItWhileItIsForSale()
    {
        await EnableOrdering();
        await InTenant(s => s.GetRequiredService<ShippingMethodService>()
            .SaveAsync(null, new ShippingMethodInput { Name = "Post", PriceToman = "45000" }, Ct));
        var (cover, red) = (await AddImage(), await AddImage());
        await AddProduct(await AddCategory("Velvets"), "Velvet", p =>
        {
            p.ImageIds = [cover];
            p.Variants = [new() { ColorName = "Blue", Stock = "10" }, new() { ColorName = "Red", Stock = "10", ImageMediaId = red }];
        });
        var (blueVariant, redVariant) = (await Variant("velvet", "Blue"), await Variant("velvet", "Red"));
        var cart = $"{redVariant:N}-2_{blueVariant:N}-1";
        await SendCheckout(await OpenCheckout(cart), cart);
        var order = (await Orders()).Single();
        await EnableLogin();
        var buyer = await SignIn(Mobile);

        var html = await buyer.Html("/account");
        html.ShouldContain($"/media/{red:N}/");
        html.ShouldContain($"/media/{cover:N}/");
        html = await buyer.Html($"/order/{order.AccessToken}");
        html.ShouldContain($"href=\"/shop/p/velvet?color={redVariant:N}\"");
        html.ShouldContain("۲ متر × ۱۸۵٬۰۰۰ تومان");

        await Change(db => db.Set<ShopProduct>().ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PublishStatus.Archived), Ct));
        html = await buyer.Html($"/order/{order.AccessToken}");
        html.ShouldNotContain("/shop/p/velvet");
        html.ShouldContain($"/media/{red:N}/");
        html.ShouldContain("Velvet Red");
    }

    [Fact]
    [Trait("Feature", "F-SHP-38")]
    public async Task Orders_AreSeparatedOnceThereAreMoreThanThree()
    {
        await EnableLogin();
        await AddOrders(("WAITS", OrderStatus.PendingPayment), ("THERE", OrderStatus.Delivered), ("NOT", OrderStatus.Cancelled));
        var buyer = await SignIn(Mobile);
        (await buyer.Html("/account")).ShouldNotContain("show=");

        await AddOrders(("GOES", OrderStatus.Shipped), ("LATE", OrderStatus.Expired), ("BACK", OrderStatus.Cancelled));
        await Change(async db =>
        {
            var back = await db.Set<Order>().SingleAsync(o => o.ReferenceCode == "SH-BACK", Ct);
            db.Add(new OrderReturn(back.Id, OrderReturnReason.Other, null, 500_000, []));
            await db.SaveChangesAsync(Ct);
        });

        async Task<string[]> Shown(string query)
        {
            var html = await buyer.Html($"/account{query}");
            return [.. Regex.Matches(html, "<h2><a[^>]*>.*?SH-([A-Z]+)").Select(m => m.Groups[1].Value).Order()];
        }

        (await buyer.Html("/account")).ShouldContain("href=\"/account?show=open\"");
        (await Shown("?show=open")).ShouldBe(["BACK", "GOES", "WAITS"]);
        (await Shown("?show=delivered")).ShouldBe(["THERE"]);
        (await Shown("?show=ended")).ShouldBe(["BACK", "LATE", "NOT"]);
        foreach (var all in new[] { "?show=all", "?show=", "?show=7", "?show=%3Cb%3E" })
        {
            (await Shown(all)).Length.ShouldBe(6, all);
        }

        (await buyer.Get("/account?show=open&page=2")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // The next page is one of the same part.
        await AddOrders([.. Enumerable.Range(0, 11).Select(i => ($"MORE{(char)('A' + i)}", OrderStatus.Paid))]);
        (await buyer.Html("/account?show=open")).ShouldContain("href=\"/account?show=open&amp;page=2\"");
        (await Shown("?show=open&page=2")).Length.ShouldBe(4);

        var stranger = await SignIn("09120000003");
        (await stranger.Html("/account?show=open")).ShouldNotContain("SH-");
    }

    [Fact]
    [Trait("Feature", "F-SHP-39")]
    public async Task Order_OverTheCounter_HasNoStepsAndNoAddress()
    {
        var variant = await AddOrderable();
        (await Manual(s => s.PlaceAsync(
            Guid.CreateVersion7(),
            new()
            {
                Source = OrderSource.InStore,
                Lines = [new() { VariantId = variant, Quantity = "2" }],
                PaymentMethod = ManualPaymentMethod.Cash,
                Recipient = new() { Mobile = Mobile },
            },
            Ct))).IsSuccess.ShouldBeTrue();
        var order = (await Orders()).Single();
        await EnableLogin();
        var buyer = await SignIn(Mobile);

        (await buyer.Html("/account")).ShouldContain("خرید حضوری از فروشگاه.");
        var html = await buyer.Html($"/order/{order.AccessToken}");
        html.ShouldContain("خرید حضوری از فروشگاه.");
        html.ShouldNotContain("class=\"steps\"");
        html.ShouldNotContain("کد پستی");
        html.ShouldNotContain("گیرنده");
    }

    [Fact]
    [Trait("Feature", "F-SHP-39")]
    public async Task Order_OffersHelp_AndTheWayBackOnlyToItsBuyer()
    {
        var (order, _, _) = await PlacePaidOrder();
        await EnableLogin();
        var path = $"/order/{order.AccessToken}";
        (await Html(path)).ShouldNotContain("سؤال دارید؟", customMessage: "the shop has given no way to reach it");

        await SaveSettings();
        var html = await Html(path);
        html.ShouldContain("برای لغو سفارش یا اصلاح نشانی");
        html.ShouldContain("href=\"tel:09121234567\"");

        await InTenant(s => s.GetRequiredService<StorePageService>().SaveAsync(
            null, new StorePageInput { Title = "Sending back", Slug = "returns", BodyHtml = "<p>x</p>", Status = PublishStatus.Published }, Ct));
        (await Html(path)).ShouldNotContain("class=\"order-parts__link\"", customMessage: "nothing has arrived yet");
        foreach (var status in new[] { OrderStatus.Preparing, OrderStatus.Shipped, OrderStatus.Delivered })
        {
            await Advance(order.Id, status);
        }

        (await Html(path)).ShouldContain("class=\"order-parts__link\" href=\"/p/returns\"");

        (await (await SignIn(Mobile)).Html(path)).ShouldContain("class=\"breadcrumb\"");
        (await Html(path)).ShouldNotContain("class=\"breadcrumb\"");
        (await (await SignIn("09120000004")).Html(path)).ShouldNotContain("class=\"breadcrumb\"");
    }

    [Fact]
    [Trait("Feature", "F-SHP-40")]
    public async Task Addresses_TheBuyerChoosesTheOneOfTheNextPurchase()
    {
        var cart = $"{await AddOrderable():N}-1";
        await EnableLogin();
        var buyer = await SignIn(Mobile);
        await buyer.Post("/account/addresses/new", Address("Street 1"));
        (await buyer.Html("/account/addresses")).ShouldNotContain("نشانی خرید بعدی");
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        await buyer.Post("/account/addresses/new", Address("Street 2"));

        async Task<string> First()
        {
            var html = await buyer.Html("/account/addresses");
            Regex.Count(html, "<span class=\"status status--delivered\">نشانی خرید بعدی</span>").ShouldBe(1);
            return Regex.Match(html, "Street [12]").Value;
        }

        (await First()).ShouldBe("Street 2");
        var use = Regex.Match(await buyer.Html("/account/addresses"), "action=\"(/account/addresses\\?handler=Use&amp;id=[0-9a-f]{32})\"")
            .Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal);
        site.Clock.Advance(TimeSpan.FromMinutes(1));

        // Not by somebody else, and not from another site.
        (await (await SignIn("09120000005")).Post(use)).ShouldBeRedirectTo("/account/addresses");
        (await buyer.Post(use, "https://evil.example")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await First()).ShouldBe("Street 2");

        (await buyer.Post(use)).ShouldBeRedirectTo("/account/addresses?done=Chosen");
        (await buyer.Html("/account/addresses?done=Chosen")).ShouldContain("با این نشانی شروع می‌شود");
        (await First()).ShouldBe("Street 1");
        var checkout = await (await buyer.Get("/checkout", cart)).Content.ReadAsStringAsync(Ct);
        var chosen = Regex.Match(checkout, "name=\"Input.AddressId\" value=\"([^\"]+)\" checked").Groups[1].Value;
        Guid.Parse(chosen).ShouldBe(Guid.Parse(use[^32..]));

        (await buyer.Html("/account/addresses?done=nonsense")).ShouldNotContain("notice--good");
    }

    [Fact]
    [Trait("Feature", "F-SHP-40")]
    public async Task Addresses_SaySoWhenSomethingChanged_AndKeepNoneTwice()
    {
        await EnableLogin();
        var buyer = await SignIn(Mobile);
        var form = await buyer.Html("/account/addresses/new");
        form.ShouldContain("aria-describedby=\"checkout-postalcode-hint\"");
        form.ShouldNotContain("value=\"Sara\"");
        var wrong = await buyer.Post("/account/addresses/new", Address("Street 1", ("Input.PostalCode", "1")));
        (await wrong.Content.ReadAsStringAsync(Ct)).ShouldContain("aria-describedby=\"checkout-postalcode-hint checkout-postalcode-error\"");

        await buyer.Post("/account/addresses/new", Address("Street 1"));
        (await buyer.Html("/account/addresses?done=Saved")).ShouldContain("نشانی ذخیره شد.");
        (await buyer.Html("/account/addresses/new")).ShouldContain("value=\"Sara\"");
        await buyer.Post("/account/addresses/new", Address(" Street 1 ", ("Input.PostalCode", "۱۲۳۴۵۶۷۸۹۰")));
        await Change(async db => (await db.Set<BuyerAddress>().CountAsync(Ct)).ShouldBe(1));

        var edit = Regex.Match(await buyer.Html("/account/addresses"), "href=\"(/account/addresses/[0-9a-f]{32})\"").Groups[1].Value;
        (await buyer.Html(edit)).ShouldContain("با این تغییر عوض نمی‌شوند");

        for (var i = 2; i <= BuyerAddressService.MaxCount; i++)
        {
            await buyer.Post("/account/addresses/new", Address($"Street {i}"));
        }

        (await buyer.Html("/account/addresses")).ShouldContain("۱۰ نشانی ذخیره کرده‌اید");

        // One that is there already needs no room.
        (await buyer.Post("/account/addresses/new", Address("Street 3"))).ShouldBeRedirectTo("/account/addresses?done=Saved");
    }

    private string Day() => site.App.Services.GetRequiredService<IDateFormatter>().FormatDate(site.Clock.GetUtcNow());

    private async Task Advance(Guid order, OrderStatus to, string? trackingCode = null) =>
        (await Handle(s => s.AdvanceAsync(order, to, trackingCode, Ct, hasNoTrackingCode: trackingCode is null))).IsSuccess.ShouldBeTrue();

    private Task AddOrders(params (string Code, OrderStatus Status)[] orders) => Change(async db =>
    {
        foreach (var (code, status) in orders)
        {
            var order = Order.Place(
                Guid.CreateVersion7(),
                $"SH-{code}",
                Guid.CreateVersion7().ToString("N"),
                new OrderRecipient("a", Mobile, "b", "c", "d", "1234567890", null),
                new ShippingMethodValues("Post", null, 0, IsPaidToCarrier: false, IsActive: true),
                [],
                site.Clock.GetUtcNow().AddMinutes(30),
                ipHash: null,
                buyerId: null);
            db.Add(order);
            db.Entry(order).Property(o => o.Status).CurrentValue = status;
            if (status == OrderStatus.Cancelled)
            {
                db.Entry(order).Property(o => o.CancelReason).CurrentValue = OrderCancelReason.Other;
            }
        }

        await db.SaveChangesAsync(Ct);
    });
}
