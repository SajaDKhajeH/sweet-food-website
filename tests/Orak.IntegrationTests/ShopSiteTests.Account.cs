using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Forms.Sms;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

/// <summary>Buyers who sign in with a code (ADR-0019), with forms and links only.</summary>
public sealed partial class ShopSiteTests
{
    private const string Mobile = "09121234567";

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Login_WithTheCodeOnThePage_OpensTheAccountUntilTheBuyerLeaves()
    {
        await EnableLogin();
        var buyer = NewBuyer();
        (await buyer.Location("/account")).ShouldBe("/account/login");
        (await buyer.Location("/account/addresses")).ShouldBe("/account/login");
        (await buyer.Location("/account/code")).ShouldStartWith("/account/login?");

        (await buyer.Html("/account/login")).ShouldContain("این سایت آزمایشی است");
        (await buyer.Post("/account/login", ("Mobile", "۰۹۱۲ ۱۲۳ ۴۵۶۷"))).ShouldBeRedirectTo("/account/code");
        var page = await buyer.Get("/account/code");
        page.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var html = await page.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("content=\"noindex\"");
        html.ShouldNotContain(" style=");
        var code = ShownCode(html);

        (await buyer.Post("/account/code", ("code", Persian(code)))).ShouldBeRedirectTo("/account");
        var account = await buyer.Get("/account");
        account.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await account.Content.ReadAsStringAsync(Ct)).ShouldContain(Persian(Mobile));
        (await buyer.Location("/account/login")).ShouldBe("/account");
        (await buyer.Location("/account/code")).ShouldBe("/account");

        // Only a hash of the secret is stored, and leaving makes the secret worthless everywhere.
        var secret = buyer.Cookies["orak.buyer"];
        await Change(async db => (await db.Set<BuyerSession>().SingleAsync(Ct)).TokenHash.ShouldNotContain(secret));
        (await buyer.Post("/account?handler=Logout")).ShouldBeRedirectTo("/");
        buyer.Cookies.ShouldNotContainKey("orak.buyer");
        buyer.Cookies["orak.buyer"] = secret;
        (await buyer.Location("/account")).ShouldBe("/account/login");
        await Change(async db => (await db.Set<Buyer>().SingleAsync(Ct)).Mobile.ShouldBe(Mobile));
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Login_SecretsStayInTheBrowser()
    {
        await EnableLogin();
        var buyer = NewBuyer();
        var asked = await buyer.Post("/account/login", ("Mobile", Mobile));
        var entered = await buyer.Post("/account/code", ("code", ShownCode(await buyer.Html("/account/code"))));

        foreach (var cookie in asked.Headers.GetValues("Set-Cookie").Concat(entered.Headers.GetValues("Set-Cookie").Where(c => !c.StartsWith("orak.favorites-count=", StringComparison.Ordinal))))
        {
            cookie.ShouldContain("httponly", Case.Insensitive);
            cookie.ShouldContain("samesite=lax", Case.Insensitive);
            cookie.ShouldContain("path=/", Case.Insensitive);
        }

        entered.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("orak.buyer=", StringComparison.Ordinal)).ShouldContain("max-age=7776000");

        // Over HTTPS nobody but this host can write them.
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_address.Replace("http:", "https:", StringComparison.Ordinal)}/account/login")
        {
            Content = new FormUrlEncodedContent([new("Mobile", "09121110000")]),
        };
        request.Headers.Add("Origin", request.RequestUri!.GetLeftPart(UriPartial.Authority));
        var secure = (await _client.SendAsync(request, Ct)).Headers.GetValues("Set-Cookie").ShouldHaveSingleItem();
        secure.ShouldStartWith("__Host-orak.login=");
        secure.ShouldContain("; secure", Case.Insensitive);
        secure.ShouldNotContain("domain=", Case.Insensitive);
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Login_WrongOrOldCode_OpensNothing()
    {
        await EnableLogin();
        var buyer = NewBuyer();
        foreach (var wrong in new[] { "0912", string.Empty, new string('1', 40), "abc" })
        {
            var refused = await buyer.Post("/account/login", ("Mobile", wrong));
            (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("شماره موبایل را کامل وارد کنید");
        }

        await buyer.Post("/account/login", ("Mobile", Mobile));
        var code = ShownCode(await buyer.Html("/account/code"));
        for (var i = 0; i < 5; i++)
        {
            var refused = await buyer.Post("/account/code", ("code", code == "111111" ? "222222" : "111111"));
            (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("این کد درست نیست");
        }

        // Five are enough: the right one comes too late.
        (await buyer.Post("/account/code", ("code", code))).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Another one works, but only for its two minutes, and then the page no longer shows it.
        (await buyer.Post("/account/code?handler=Resend")).ShouldBeRedirectTo("/account/code?sent=true");
        code = ShownCode(await buyer.Html("/account/code"));
        site.Clock.Advance(TimeSpan.FromMinutes(2));
        (await buyer.Post("/account/code", ("code", code))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await buyer.Html("/account/code")).ShouldNotContain("login__shown");

        site.Clock.Advance(TimeSpan.FromMinutes(14));
        (await buyer.Post("/account/code", ("code", code))).ShouldBeRedirectTo("/account/login?over=true");
        await Change(async db => (await db.Set<BuyerSession>().AnyAsync(Ct)).ShouldBeFalse());
        await Change(async db => (await db.Set<Buyer>().AnyAsync(Ct)).ShouldBeFalse());
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Login_OfOneShop_OpensNothingInAnother()
    {
        await EnableLogin();
        var buyer = NewBuyer();
        await buyer.Post("/account/login", ("Mobile", Mobile));
        var code = ShownCode(await buyer.Html("/account/code"));
        var first = (_address, _tenant);

        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        await EnableLogin();
        (await buyer.Post("/account/code", ("code", code))).ShouldBeRedirectTo("/account/login?over=true");

        (_address, _tenant) = first;
        (await buyer.Post("/account/code", ("code", code))).ShouldBeRedirectTo("/account");

        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        await EnableLogin();
        (await buyer.Location("/account")).ShouldBe("/account/login");
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Login_EndsAfterNinetyDays()
    {
        await EnableLogin();
        var buyer = await SignIn(Mobile);

        site.Clock.Advance(BuyerSessions.Lifetime - TimeSpan.FromMinutes(1));
        (await buyer.Get("/account")).StatusCode.ShouldBe(HttpStatusCode.OK);
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        (await buyer.Location("/account")).ShouldBe("/account/login");

        // The old row goes with the next sign-in.
        await SignIn(Mobile);
        await Change(async db => (await db.Set<BuyerSession>().CountAsync(Ct)).ShouldBe(1));
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Login_WithAShownCode_CountsOnlyWhileCodesAreShown()
    {
        await EnableLogin();
        var buyer = await SignIn(Mobile);
        (await buyer.Get("/account")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var file = Path.GetTempFileName();
        await using var app = site.App.WithWebHostBuilder(builder => builder.UseSetting("Sms:FakeFile", file));
        _client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

        await Change(db => db.Set<ShopSettings>().ExecuteUpdateAsync(s => s.SetProperty(x => x.ShowsLoginCode, false), Ct));

        // Nobody proved to hold the number.
        (await buyer.Location("/account")).ShouldBe("/account/login");

        // A code that was sent is another thing.
        await buyer.Post("/account/login", ("Mobile", Mobile));
        var code = app.Services.GetRequiredService<FakeSmsSender>().Sent.Last(m => m.To == Mobile).Code;
        (await buyer.Post("/account/code", ("code", code))).ShouldBeRedirectTo("/account");
        (await buyer.Get("/account")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task LogoutEverywhere_EndsTheSessionsOfThisBuyerOnly()
    {
        await EnableLogin();
        var (phone, computer, other) = (await SignIn(Mobile), await SignIn(Mobile), await SignIn("09121110000"));
        (await phone.Html("/account")).ShouldContain("handler=LogoutAll");

        (await phone.Post("/account?handler=LogoutAll")).ShouldBeRedirectTo("/");

        phone.Cookies.ShouldNotContainKey("orak.buyer");
        (await computer.Location("/account")).ShouldBe("/account/login");
        (await other.Get("/account")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Nobody is signed in any more, so there is nothing to end.
        (await computer.Post("/account?handler=LogoutAll")).ShouldBeRedirectTo("/account/login");
        (await other.Get("/account")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Login_BySms_SendsTheCodeAndKeepsItNowhere()
    {
        var file = Path.GetTempFileName();
        await using var app = site.App.WithWebHostBuilder(builder => builder.UseSetting("Sms:FakeFile", file));
        _client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        await EnableOrdering();
        var buyer = NewBuyer();

        (await buyer.Html("/account/login")).ShouldNotContain("آزمایشی");
        (await buyer.Post("/account/login", ("Mobile", "09123334455"))).ShouldBeRedirectTo("/account/code");

        var sent = app.Services.GetRequiredService<FakeSmsSender>().Sent.Where(m => m.To == "09123334455").ShouldHaveSingleItem();
        sent.ShouldBe(new SmsMessage("09123334455", BuyerLoginService.Template, sent.Code, Name: "Test shop"));
        sent.Code.ShouldMatch("^[0-9]{6}$");
        var html = await buyer.Html("/account/code");
        html.ShouldContain(Persian("09123334455"));
        html.ShouldNotContain(sent.Code);
        html.ShouldNotContain(Persian(sent.Code));
        (await Queue()).ShouldBeEmpty();
        (await buyer.Post("/account/code", ("code", sent.Code))).ShouldBeRedirectTo("/account");
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Login_WhereNoCodeWouldArrive_IsNotOffered()
    {
        await EnableOrdering();
        (await Status("/account/login")).ShouldBe(HttpStatusCode.NotFound);
        (await Html("/")).ShouldNotContain("/account");

        await Change(db => db.Set<ShopSettings>().ExecuteUpdateAsync(s => s.SetProperty(x => x.ShowsLoginCode, true), Ct));
        (await Status("/account/login")).ShouldBe(HttpStatusCode.OK);
        (await Html("/")).ShouldContain("href=\"/account\"");
    }

    [Theory]
    [Trait("Feature", "F-SHP-19")]
    [InlineData("Staging", "Fake", "false", true)]
    [InlineData("Staging", "Zarinpal", "true", true)]
    [InlineData("Staging", "Zarinpal", "false", false)]
    [InlineData("Staging", "None", "false", false)]
    [InlineData("Production", "Zarinpal", "false", false)]
    [InlineData("Production", "None", "false", false)]
    public void ShownCode_IsImpossibleWhereMoneyIsReal(string environment, string provider, string sandbox, bool isPossible)
    {
        var delivery = new LoginCodeDelivery(
            null!,
            new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = environment },
            Microsoft.Extensions.Options.Options.Create(new PaymentOptions { Provider = provider, Sandbox = bool.Parse(sandbox) }),
            Microsoft.Extensions.Options.Options.Create(new SmsOptions()));

        delivery.CanBeShown.ShouldBe(isPossible);
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task ShownCode_StoredSwitchCountsForNothingWithARealGateway()
    {
        await EnableLogin();
        await using var app = site.App.WithWebHostBuilder(
            builder => builder.UseSetting("Payments:Provider", "Zarinpal").UseSetting("Payments:Sandbox", "false"));
        _client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

        (await Status("/account/login")).ShouldBe(HttpStatusCode.NotFound);
        (await NewBuyer().Post("/account/login", ("Mobile", Mobile))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Login_CodesPerNumberAreLimited()
    {
        await EnableOrdering();
        var file = Path.GetTempFileName();
        await using var app = site.App.WithWebHostBuilder(builder => builder.UseSetting("Sms:FakeFile", file));
        _client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        var buyer = NewBuyer();
        for (var i = 0; i < 3; i++)
        {
            (await buyer.Post("/account/login", ("Mobile", "09125550000"))).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        }

        var refused = await buyer.Post("/account/login", ("Mobile", "0098 912 555 0000"));
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("چند بار پشت سر هم");
        refused = await buyer.Post("/account/code?handler=Resend");
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("چند بار پشت سر هم");
        (await buyer.Post("/account/login", ("Mobile", "09125550001"))).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    public async Task Account_FormsAreLimitedPerAddress_AndNotForOtherSites()
    {
        await EnableLogin();
        var buyer = await SignIn(Mobile);
        foreach (var path in new[] { "/account/login", "/account/code", "/account?handler=Logout", "/account/addresses/new" })
        {
            (await buyer.Post(path, "https://evil.example")).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
        }

        (await buyer.Get("/account")).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var app = site.App.WithWebHostBuilder(b => b.UseSetting("RateLimits:AccountPerMinutePerIp", "2"));
        _client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        var other = NewBuyer();
        await other.Post("/account/login");
        await other.Post("/account/code");
        (await other.Post("/account/login")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await other.Get("/account/login")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Feature", "F-SHP-20")]
    public async Task Orders_OfTheNumberAndOfTheAccount_AndOfNobodyElse()
    {
        // Bought as a guest, before the first sign-in.
        var (guest, _, variant) = await PlacePaidOrder();
        await EnableLogin();
        var buyer = await SignIn(Mobile);
        var html = await buyer.Html("/account");
        html.ShouldContain(guest.ReferenceCode);
        html.ShouldContain($"href=\"/order/{guest.AccessToken}\"");
        html.ShouldContain("Velvet");

        // Its address is there already.
        (await buyer.Html("/account/addresses")).ShouldContain("Street 1");

        // Signed in, for somebody else.
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        var cart = $"{variant:N}-1";
        var form = Read(await (await buyer.Get("/checkout", cart)).Content.ReadAsStringAsync(Ct));
        (await buyer.Post("/checkout", Checkout(form, ("Input.Mobile", "09351112233")), cart)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var gift = (await Orders()).Single(o => o.Id != guest.Id);
        gift.BuyerId.ShouldNotBeNull();
        html = await buyer.Html("/account");
        html.ShouldContain(gift.ReferenceCode);
        html.ShouldContain("دیدن سفارش و پرداخت");
        html.IndexOf(gift.ReferenceCode, StringComparison.Ordinal).ShouldBeLessThan(html.IndexOf(guest.ReferenceCode, StringComparison.Ordinal));

        var stranger = await SignIn("09120000000");
        html = await stranger.Html("/account");
        html.ShouldNotContain("SH-");
        html.ShouldContain("هنوز سفارشی با این شماره");
        (await stranger.Html("/account/addresses")).ShouldNotContain("Street 1");

        // The same number in another shop is another buyer.
        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        await EnableLogin();
        (await (await SignIn(Mobile)).Html("/account")).ShouldNotContain("SH-");
    }

    [Fact]
    [Trait("Feature", "F-SHP-20")]
    public async Task Orders_StandOnPages()
    {
        var (order, _, _) = await PlacePaidOrder();
        await EnableLogin();
        await Change(async db =>
        {
            for (var i = 0; i < 10; i++)
            {
                db.Add(Order.Place(
                    Guid.CreateVersion7(),
                    $"SH-OLD-{i}",
                    Guid.CreateVersion7().ToString("N"),
                    new OrderRecipient("a", Mobile, "b", "c", "d", "1234567890", null),
                    new ShippingMethodValues("Post", null, 0, IsPaidToCarrier: false, IsActive: true),
                    [],
                    site.Clock.GetUtcNow(),
                    ipHash: null,
                    buyerId: null));
            }

            await db.SaveChangesAsync(Ct);
        });
        await Change(db => db.Set<Order>().Where(o => o.Id == order.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.CreatedAt, site.Clock.GetUtcNow().AddDays(-1)), Ct));
        var buyer = await SignIn(Mobile);

        var first = await buyer.Html("/account");
        first.ShouldNotContain(order.ReferenceCode);
        first.ShouldContain("href=\"/account?page=2\"");
        (await buyer.Html("/account?page=2")).ShouldContain(order.ReferenceCode);
        (await buyer.Get("/account?page=3")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await buyer.Get("/account?page=0")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-SHP-20")]
    public async Task Addresses_AreKeptByTheirBuyerAlone()
    {
        await EnableLogin();
        var buyer = await SignIn(Mobile);
        (await buyer.Html("/account/addresses/new")).ShouldContain($"value=\"{Mobile}\"");
        var wrong = await buyer.Post("/account/addresses/new", Address("Street 1", ("Input.PostalCode", "1")));
        var html = await wrong.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("کد پستی باید ۱۰ رقم باشد.");
        html.ShouldContain("value=\"Sara\"");

        (await buyer.Post("/account/addresses/new", Address("Street 1"))).ShouldBeRedirectTo("/account/addresses?done=Saved");
        var edit = Regex.Match(await buyer.Html("/account/addresses"), "href=\"(/account/addresses/[0-9a-f]{32})\"").Groups[1].Value;
        (await buyer.Post(edit, Address("Street 2"))).ShouldBeRedirectTo("/account/addresses?done=Saved");
        html = await buyer.Html("/account/addresses");
        html.ShouldContain("Street 2");
        html.ShouldNotContain("Street 1");

        var stranger = await SignIn("09120000001");
        (await stranger.Get(edit)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await (await stranger.Post(edit, Address("Stolen"))).Content.ReadAsStringAsync(Ct)).ShouldContain("دیگر در دسترس نیست");
        var delete = $"/account/addresses?handler=Delete&id={edit[^32..]}";
        (await stranger.Post(delete)).ShouldBeRedirectTo("/account/addresses");
        (await buyer.Html("/account/addresses")).ShouldContain("Street 2");

        (await buyer.Post(delete)).ShouldBeRedirectTo("/account/addresses?done=Deleted");
        (await buyer.Html("/account/addresses")).ShouldNotContain("Street 2");

        for (var i = 0; i < BuyerAddressService.MaxCount; i++)
        {
            await buyer.Post("/account/addresses/new", Address($"Street {i}"));
        }

        (await buyer.Html("/account/addresses")).ShouldNotContain("/account/addresses/new");
        var tooMany = await buyer.Post("/account/addresses/new", Address("One more"));
        (await tooMany.Content.ReadAsStringAsync(Ct)).ShouldContain("بیشتر از ۱۰ نشانی");
    }

    [Fact]
    [Trait("Feature", "F-SHP-20")]
    public async Task Checkout_SignedIn_KeepsTheAddressAndOffersItNextTime()
    {
        var cart = $"{await AddOrderable():N}-1";
        await EnableLogin();
        async Task<CheckoutForm> Open(Visitor who) => Read(await (await who.Get("/checkout", cart)).Content.ReadAsStringAsync(Ct));

        (await Open(NewBuyer())).Html.ShouldContain("href=\"/account/login?checkout=true\"");
        var buyer = await SignIn(Mobile, "?checkout=true");
        var form = await Open(buyer);
        form.Html.ShouldNotContain("/account/login");
        form.Html.ShouldNotContain("Input.AddressId");
        form.Html.ShouldContain($"value=\"{Mobile}\"");
        Regex.IsMatch(form.Html, "name=\"Input.SaveAddress\"[^>]* checked").ShouldBeTrue();
        await buyer.Post("/checkout", Checkout(form, ("Input.SaveAddress", "true")), cart);

        // Nothing is typed the second time.
        form = await Open(buyer);
        var saved = Regex.Match(form.Html, "name=\"Input.AddressId\" value=\"([^\"]+)\" checked").Groups[1].Value;
        saved.ShouldNotBeEmpty();
        var fields = Checkout(form, ("Input.AddressId", saved)).Where(f => f.Name is not (
            "Input.FullName" or "Input.Mobile" or "Input.Province" or "Input.City" or "Input.Address" or "Input.PostalCode")).ToArray();
        (await buyer.Post("/checkout", fields, cart)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var orders = await Orders();
        orders.Count.ShouldBe(2);
        orders.ShouldAllBe(o => o.Address == "Street 1" && o.FullName == "Sara" && o.BuyerId != null);

        // Another address, not to be kept; and the same one again, which is not kept twice.
        await buyer.Post("/checkout", Checkout(await Open(buyer), ("Input.AddressId", string.Empty), ("Input.Address", "Street 9")), cart);
        await buyer.Post("/checkout", Checkout(await Open(buyer), ("Input.AddressId", string.Empty), ("Input.SaveAddress", "true")), cart);
        (await Orders()).Count.ShouldBe(4);
        await Change(async db => (await db.Set<BuyerAddress>().SingleAsync(Ct)).Address.ShouldBe("Street 1"));

        // Not for a guest, nor for somebody else.
        foreach (var other in new[] { NewBuyer(), await SignIn("09120000002") })
        {
            var refused = await other.Post("/checkout", Checkout(await Open(other), ("Input.AddressId", saved)), cart);
            refused.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("دیگر در دسترس نیست");
        }

        (await Orders()).Count.ShouldBe(4);
    }

    [Fact]
    [Trait("Feature", "F-SHP-19")]
    [Trait("Feature", "F-PUB-04")]
    public async Task CachedPages_ShowNothingOfTheBuyer()
    {
        // Not the number in the footer.
        const string number = "09124445566";
        await UseCachedShop();
        await EnableLogin();
        await Publish(_tenant);
        await NextPoll();
        var buyer = await SignIn(number);

        foreach (var path in new[] { "/", "/shop", "/shop/p/velvet" })
        {
            var html = await buyer.Html(path);
            html.ShouldNotContain(number);
            html.ShouldNotContain(Persian(number));
            html.ShouldNotContain("handler=Logout");
            (await Html(path)).ShouldBe(html);
        }
    }

    /// <summary>A shop that shows the codes, as a test site does.</summary>
    private async Task EnableLogin()
    {
        var exists = false;
        await Change(async db => exists = await db.Set<ShopSettings>().AnyAsync(Ct));
        if (!exists)
        {
            await EnableOrdering();
        }

        await Change(db => db.Set<ShopSettings>().ExecuteUpdateAsync(s => s.SetProperty(x => x.ShowsLoginCode, true), Ct));
    }

    private Visitor NewBuyer() => new(this);

    private async Task<Visitor> SignIn(string mobile, string query = "")
    {
        var buyer = NewBuyer();
        (await buyer.Post($"/account/login{query}", ("Mobile", mobile))).ShouldBeRedirectTo($"/account/code{query}");
        var code = ShownCode(await buyer.Html($"/account/code{query}"));
        (await buyer.Post($"/account/code{query}", ("code", code))).ShouldBeRedirectTo(query.Length == 0 ? "/account" : "/checkout");
        return buyer;
    }

    private static string ShownCode(string html) => string.Concat(
        Regex.Match(html, "login__shown\"><bdi dir=\"ltr\">([۰-۹]{6})</bdi>").Groups[1].Value.Select(c => (char)(c - '۰' + '0')));

    private static string Persian(string digits) => Orak.SharedKernel.Text.FaDigits.ToPersian(digits);

    private static (string Name, string Value)[] Address(string address, params (string Name, string Value)[] changes) =>
        Fields(
            [
                ("Input.FullName", "Sara"), ("Input.Mobile", Mobile), ("Input.Province", "Gilan"), ("Input.City", "Rasht"),
                ("Input.Address", address), ("Input.PostalCode", "1234567890"),
            ],
            changes);

    private static (string Name, string Value)[] Checkout(CheckoutForm form, params (string Name, string Value)[] changes) =>
        Fields(
            [
                .. Address("Street 1"),
                ("token", form.Token), ("seen", form.Seen), ("Input.ShippingMethodId", form.Shipping), ("Input.AcceptsTerms", "true"),
            ],
            changes);

    private static (string Name, string Value)[] Fields((string Name, string Value)[] all, (string Name, string Value)[] changes) =>
        [.. all.Where(f => changes.All(c => c.Name != f.Name)), .. changes];

    /// <summary>A browser: it keeps the cookies.</summary>
    private sealed class Visitor(ShopSiteTests tests)
    {
        public Dictionary<string, string> Cookies { get; } = [];

        public Task<HttpResponseMessage> Get(string path, string? cart = null) => Send(HttpMethod.Get, path, null, cart, null);

        public Task<HttpResponseMessage> Post(string path, params (string Name, string Value)[] fields) => Post(path, fields, null);

        public Task<HttpResponseMessage> Post(string path, (string Name, string Value)[] fields, string? cart) =>
            Send(HttpMethod.Post, path, fields, cart, tests._address);

        public Task<HttpResponseMessage> Post(string path, string origin) => Send(HttpMethod.Post, path, [], null, origin);

        public Task<HttpResponseMessage> PostForJson(string path, params (string Name, string Value)[] fields) =>
            Send(HttpMethod.Post, path, fields, null, tests._address, "application/json");

        public async Task<string> Html(string path)
        {
            var response = await Get(path);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, $"{path} {response.Headers.Location}");
            return await response.Content.ReadAsStringAsync(Ct);
        }

        public async Task<string> Location(string path) => (await Get(path)).Headers.Location.ShouldNotBeNull(path).OriginalString;

        private async Task<HttpResponseMessage> Send(
            HttpMethod method, string path, (string Name, string Value)[]? fields, string? cart, string? origin, string? accept = null)
        {
            using var request = new HttpRequestMessage(method, tests._address + path);
            if (accept is not null)
            {
                request.Headers.Add("Accept", accept);
            }

            if (fields is not null)
            {
                request.Content = new FormUrlEncodedContent(fields.Select(f => KeyValuePair.Create(f.Name, f.Value)));
                request.Headers.Add("Origin", origin);
            }

            var cookies = Cookies.Select(c => $"{c.Key}={c.Value}").ToList();
            if (cart is not null)
            {
                cookies.Add($"orak.cart={cart}");
            }

            if (cookies.Count > 0)
            {
                request.Headers.Add("Cookie", string.Join("; ", cookies));
            }

            var response = await tests._client.SendAsync(request, Ct);
            foreach (var cookie in response.Headers.TryGetValues("Set-Cookie", out var set) ? set : [])
            {
                var (name, value) = (cookie[..cookie.IndexOf('=')], cookie[(cookie.IndexOf('=') + 1)..cookie.IndexOf(';')]);
                if (value.Length == 0)
                {
                    Cookies.Remove(name);
                }
                else if (name != "orak.cart")
                {
                    Cookies[name] = value;
                }
            }

            return response;
        }
    }
}

internal static class RedirectAssertions
{
    public static void ShouldBeRedirectTo(this HttpResponseMessage response, string address)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.ShouldBe(address);
    }
}
