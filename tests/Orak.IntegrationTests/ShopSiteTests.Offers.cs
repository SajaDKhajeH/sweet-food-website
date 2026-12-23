using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Content.Domain;
using Orak.Modules.Content.Services;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Reports;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.IntegrationTests;

/// <summary>Free shipping, the announcement, the limit of low stock and who hears of a new order.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-36")]
    public async Task FreeShipping_CountsTheGoodsAloneFromTheAmountOn()
    {
        var variant = await AddOrderable();
        var post = await OfferFreeFrom("370000");

        (await Read("/cart", $"{variant:N}-1")).ShouldContain("با ۱۸۵٬۰۰۰ تومان خرید بیشتر، ارسال با «Post» رایگان می‌شود.");
        (await Read("/cart", $"{variant:N}-2")).ShouldContain("ارسال این سبد با «Post» رایگان است.");

        var cart = $"{variant:N}-1.5";
        IsAtGateway(await SendCheckout(await OpenCheckout(cart), cart)).ShouldBeTrue();
        cart = $"{variant:N}-2";
        IsAtGateway(await SendCheckout(await OpenCheckout(cart), cart)).ShouldBeTrue();
        (await Orders()).OrderBy(o => o.CreatedAt).ThenBy(o => o.TotalRial).Select(o => (o.ItemsTotalRial, o.ShippingPriceRial, o.TotalRial))
            .ShouldBe([(2_775_000, 450_000, 3_225_000), (3_700_000, 0, 3_700_000)], ignoreOrder: true);

        // The same for an order on the phone.
        var phone = await PlaceByPhone(variant, days: 1);
        (await Orders()).Single(o => o.Id == phone).ShippingPriceRial.ShouldBe(0);

        // The buyer saw it free, and then the offer ended: nothing is ordered at another price.
        var form = await OpenCheckout(cart);
        await OfferFreeFrom(null, post);
        (await SendCheckout(form, cart)).Headers.Location.ShouldBeNull();
        (await Orders()).Count.ShouldBe(3);
        (await Read("/cart", cart)).ShouldNotContain("cart__free");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("x")]
    [Trait("Feature", "F-SHP-36")]
    public async Task FreeShipping_WrongAmount_IsRefused(string amount) =>
        (await Use<ShippingMethodService, Result<Guid>>(s => s.SaveAsync(null, new() { Name = "Post", PriceToman = "1", FreeFromToman = amount }, Ct)))
            .Error!.Code.ShouldBe("shop.shipping.free_from_invalid");

    [Fact]
    [Trait("Feature", "F-SHP-34")]
    public async Task LowStock_FollowsTheShopUnlessTheProductSaysOtherwise()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Velvet", p => p.Variants = [new() { ColorName = "Red", Stock = "3" }, new() { ColorName = "Blue", Stock = "0" }]);
        await AddProduct(category, "Linen", p => (p.Variants, p.LowStockQuantity) = ([new() { Stock = "10" }], "12"));
        await AddProduct(category, "Rest", p => (p.Variants, p.LowStockQuantity) = ([new() { Stock = "1" }], "0"));
        (await Low()).ShouldBe(["Linen"], "the shop has no limit yet");

        (await SetLimit("x")).Error!.Code.ShouldBe("shop.product.low_stock_invalid");
        (await SetLimit("3")).IsSuccess.ShouldBeTrue();
        (await Low()).ShouldBe(["Velvet", "Linen"], ignoreOrder: true);
        (await StockLeft(new())).Value.Low.ShouldBe(2);
        await AsEditor(async () => (await Low()).Count.ShouldBe(2));

        (await SetLimit(null)).IsSuccess.ShouldBeTrue();
        (await Low()).ShouldBe(["Linen"]);

        async Task<List<string>> Low() => [.. (await StockLeft(new(State: StockState.Low))).Value.Items.Select(i => i.ProductName)];

        Task<Result<ShopSettingsInput>> SetLimit(string? limit) => Use<ShopSettingsService, Result<ShopSettingsInput>>(async s =>
        {
            var settings = (await s.GetAsync(Ct)).Value;
            settings.LowStockQuantity = limit;
            return await s.SaveAsync(settings, Ct);
        });
    }

    [Fact]
    [Trait("Feature", "F-SHP-37")]
    public async Task NewOrder_IsToldToEveryNumberOnce()
    {
        var settings = await SaveSettings();
        (settings.NotificationMobile, settings.NotificationMobile2, settings.NotificationMobile3) = ("09129998877", "x", "0912999");
        var refused = (await Use<SiteSettingsService, Result<SiteSettingsInput>>(s => s.SaveAsync(settings, Ct))).Error!;
        refused.Others.Prepend(refused).Select(e => e.Details!["field"])
            .ShouldBe([nameof(settings.NotificationMobile2), nameof(settings.NotificationMobile3)]);

        (settings.NotificationMobile2, settings.NotificationMobile3) = ("+98 912 999 8866", "09129998877");
        (await Use<SiteSettingsService, Result<SiteSettingsInput>>(s => s.SaveAsync(settings, Ct))).IsSuccess.ShouldBeTrue();
        await PlacePaidOrder();

        (await Queue()).Select(m => m.ToSms()).Where(m => m.Template == OrderMessages.NewTemplate).Select(m => m.To).ShouldBe(["09129998877", "09129998866"], ignoreOrder: true);
    }

    [Fact]
    [Trait("Feature", "F-CNT-15")]
    public async Task Announcement_IsOnEveryPageUntilItsLastDayIsOver()
    {
        await UseCachedShop();
        _client = site.Client;
        NextNoon();
        (await Html("/")).ShouldNotContain("announcement");

        await Announce("Closed <b>on 5 May</b>", "/p/about", JalaliDate.Format(Today));
        foreach (var path in new[] { "/", "/shop", "/shop/p/velvet", "/p/about", "/shop?q=velvet" })
        {
            (await Html(path)).ShouldContain("href=\"/p/about\">Closed &lt;b&gt;on ۵ May&lt;/b&gt;</a>", customMessage: path);
        }

        site.Clock.Advance(TehranTime.StartOf(Today.AddDays(1)) - site.Clock.GetUtcNow() - TimeSpan.FromMinutes(1));
        (await Html("/")).ShouldContain("Closed");
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        (await Html("/")).ShouldNotContain("Closed");
        (await Html("/shop?q=velvet")).ShouldNotContain("Closed");

        await Announce("Open again", null, null);
        (await Html("/")).ShouldContain("Open again");
        await Announce(null, null, null);
        (await Html("/")).ShouldNotContain("Open again");
        (await Audits("Announcement.Saved"), await Audits("Announcement.Removed")).ShouldBe((2, 1));

        async Task Announce(string? text, string? link, string? lastDay) =>
            (await SaveAnnouncement(i => (i.Text, i.Link, i.LastDay) = (text, link, lastDay))).Error.ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-CNT-15")]
    [Trait("Feature", "F-PUB-04")]
    public async Task Announcement_KeptPageDoesNotOutliveIt()
    {
        await UseCachedShop();
        (await SaveAnnouncement(i => i.Text = "Closed")).Error.ShouldBeNull();

        // This client has the real clock, so the end is near and not at midnight.
        var end = DateTimeOffset.UtcNow.AddSeconds(8);
        (await Use<OrakDbContext, int>(db => db.Set<SiteSettings>()
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.AnnouncementEndsAt, end), Ct))).ShouldBe(1);
        await NextPoll();

        var kept = await _client.GetAsync(_address + "/", Ct);
        (await kept.Content.ReadAsStringAsync(Ct)).ShouldContain("Closed");
        Tag(await _client.GetAsync(_address + "/", Ct)).ShouldBe(Tag(kept));

        await Task.Delay(end - DateTimeOffset.UtcNow + TimeSpan.FromSeconds(1), Ct);
        (await Html("/")).ShouldNotContain("Closed");
    }

    [Theory]
    [InlineData("Sale", "javascript:alert(1)", null, "Link")]
    [InlineData("Sale", "//evil.example", null, "Link")]
    [InlineData("Sale", "http://evil.example", null, "Link")]
    [InlineData("Sale", "/\\evil.example", null, "Link")]
    [InlineData(null, "/shop", null, "Text")]
    [InlineData("Sale", null, "1390/01/01", "LastDay")]
    [InlineData("Sale", null, "tomorrow", "LastDay")]
    [Trait("Feature", "F-CNT-15")]
    public async Task Announcement_WrongInput_NamesTheField(string? text, string? link, string? lastDay, string field)
    {
        await SaveSettings();
        (await SaveAnnouncement(i => (i.Text, i.Link, i.LastDay) = (text, link, lastDay))).Error!.Details!["field"].ShouldBe(field);
    }

    [Fact]
    [Trait("Feature", "F-CNT-15")]
    public async Task Announcement_IsWrittenByTheStaffAndKeepsTheSettings()
    {
        var before = await SaveSettings();
        await AsEditor(async () => (await SaveAnnouncement(i => i.Text = "Sale")).IsSuccess.ShouldBeTrue());

        var after = (await Use<SiteSettingsService, Result<SiteSettingsInput>>(s => s.GetAsync(Ct))).Value;
        (after.BusinessName, after.Mobile).ShouldBe((before.BusinessName, before.Mobile));

        // The form of the settings was open meanwhile.
        (await Use<SiteSettingsService, Result<SiteSettingsInput>>(s => s.SaveAsync(before, Ct))).IsSuccess.ShouldBeFalse();
    }

    private Task<Result<AnnouncementInput>> SaveAnnouncement(Action<AnnouncementInput> change) =>
        Use<AnnouncementService, Result<AnnouncementInput>>(async s =>
        {
            var input = (await s.GetAsync(Ct)).Value;
            change(input);
            return await s.SaveAsync(input, Ct);
        });

    private Task<Guid> OfferFreeFrom(string? toman, Guid? method = null) => Use<ShippingMethodService, Guid>(async s =>
    {
        var id = method ?? (await s.ListAsync(Ct)).Value.Single().Id;
        (await s.SaveAsync(id, new() { Name = "Post", PriceToman = "45000", FreeFromToman = toman, IsActive = true }, Ct)).Error.ShouldBeNull();
        return id;
    });
}
