using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>A visitor hears by SMS that a size is back (SHOP.md §12).</summary>
public sealed partial class ShopSiteTests
{
    private const string Waiting = "09123334455";

    [Fact]
    [Trait("Feature", "F-SHP-55")]
    public async Task StockAlert_TellsOnceThatTheSizeIsBack()
    {
        NextNoon();
        await OpenClothingShop();
        await AddCoat();
        var gone = await SizeOf("Red", "42");
        (await Html("/shop/p/coat")).ShouldContain("/shop/p/coat/alert");

        (await AskFor(gone, "+۹۸۹۱۲۳۳۳۴۴۵۵")).ShouldBe("/shop/p/coat/alert?sent=true");
        (await AskFor(gone, Waiting)).ShouldBe("/shop/p/coat/alert?sent=true", "the page does not tell what a number has asked for");
        (await AskFor(gone, "09123334456")).ShouldNotBeNull();
        (await Alerts()).Select(a => a.Mobile).ShouldBe([Waiting, "09123334456"], ignoreOrder: true);
        (await StockLeft(new())).Value.Waiting.Single().ShouldSatisfyAllConditions(
            w => w.People.ShouldBe(2), w => (w.ColorName, w.SizeName).ShouldBe(("Red", "42")));

        await Tell();
        (await Queue()).ShouldBeEmpty();
        await SetStock(gone, 1);
        await Task.WhenAll(Tell(), Tell());
        await Tell();

        var messages = (await Queue()).ConvertAll(m => m.ToSms());
        messages.Select(m => m.To).ShouldBe([Waiting, "09123334456"], ignoreOrder: true);
        messages[0].ShouldSatisfyAllConditions(
            m => m.Template.ShouldBe(StockAlertDispatcher.Template),
            m => m.Code.ShouldBe($"https://{new Uri(_address).Host}/shop/v/{gone:N}"),
            m => m.Name.ShouldBe("Coat"));
        (await Alerts()).ShouldBeEmpty();

        // The address in the message opens the garment in that size.
        var link = await Location($"/shop/v/{gone:N}");
        SizesOn(await Html(link)).Single(s => s.IsChosen).Size.ShouldBe("42");
        (await Status($"/shop/v/{Guid.CreateVersion7():N}")).ShouldBe(HttpStatusCode.NotFound);

        // Sold out once more, and the same number may ask once more.
        await SetStock(gone, 0);
        await AskFor(gone, Waiting);
        (await Alerts()).Count.ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-SHP-55")]
    public async Task StockAlert_IsRefusedForWhatIsNotSoldOut()
    {
        await OpenClothingShop();
        await AddCoat();
        var (gone, there, sewn) = (await SizeOf("Red", "42"), await SizeOf("Red", "38"), await SizeOf("Red", SizeNames.MadeToMeasure));
        await SetStock(sewn, 0);
        foreach (var variant in new Guid?[] { there, sewn, Guid.CreateVersion7(), null })
        {
            var html = await RefusedFor(variant, Waiting);
            html.ShouldContain("alert-choice-error");
        }

        foreach (var mobile in new[] { "", "0912", "02112345678", "x" })
        {
            var html = await RefusedFor(gone, mobile);
            html.ShouldContain("aria-invalid=\"true\"", customMessage: mobile);
            html.ShouldNotContain("alert-choice-error", customMessage: mobile);
        }

        // A form of another site, of a program, without its token, or that was open for too long.
        var form = await AlertForm();
        (await PostAlert(form, gone, Waiting, origin: "https://evil.example")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await PostAlert(form, gone, Waiting, website: "x")).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await PostAlert("x", gone, Waiting)).StatusCode.ShouldBe(HttpStatusCode.OK);
        site.Clock.Advance(TimeSpan.FromDays(3));
        (await PostAlert(form, gone, Waiting)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Alerts()).ShouldBeEmpty();

        async Task<string> RefusedFor(Guid? variant, string mobile)
        {
            var response = await PostAlert(await AlertForm(), variant, mobile);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            return await response.Content.ReadAsStringAsync(Ct);
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-55")]
    public async Task StockAlert_IsLimitedPerNumberAndPerVisitor()
    {
        await OpenClothingShop();
        var category = await AddCategory("Shirts");
        await AddProduct(category, "Shirt", p => Dress(
            p, [.. Enumerable.Range(1, StockAlertForm.MaxPerMobile + 1).Select(i => new ShopProductVariantInput { ColorName = "Red", SizeName = $"{30 + i}", Stock = "0" })]));
        var form = await AlertForm("shirt");
        var sizes = new List<Guid>();
        await Change(async db => sizes.AddRange(await db.Set<ShopProductVariant>().Select(v => v.Id).ToListAsync(Ct)));
        foreach (var size in sizes)
        {
            await PostAlert(form, size, Waiting, slug: "shirt");
        }

        (await Alerts()).Count.ShouldBe(StockAlertForm.MaxPerMobile);
        var others = Enumerable.Range(0, StockAlertForm.MaxPerDayPerAddress).Select(i => $"0935000{i:0000}").ToList();
        foreach (var mobile in others)
        {
            await PostAlert(form, sizes[0], mobile, slug: "shirt");
        }

        (await Alerts()).Count.ShouldBe(StockAlertForm.MaxPerDayPerAddress);
        (await (await PostAlert(form, sizes[0], others[^1], slug: "shirt")).Content.ReadAsStringAsync(Ct)).ShouldContain("role=\"alert\"");
        (await PostAlert(form, sizes[0], others[^1], slug: "shirt", address: "203.0.113.77")).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    [Trait("Feature", "F-SHP-55")]
    public async Task StockAlert_WaitsForTheDay_AndIsForgottenAfterASeason()
    {
        NextNoon();
        await OpenClothingShop();
        await AddCoat();
        var gone = await SizeOf("Red", "42");
        await AskFor(gone, Waiting);
        await SetStock(gone, 2);
        foreach (var hours in new[] { 10, 10 })
        {
            // At 22 and at 8.
            site.Clock.Advance(TimeSpan.FromHours(hours));
            await Tell();
            (await Queue()).ShouldBeEmpty();
        }

        // Not while the garment or the whole thing is switched off either.
        site.Clock.Advance(TimeSpan.FromHours(1));
        await Change(db => db.Set<ShopSettings>().ExecuteUpdateAsync(s => s.SetProperty(x => x.OffersStockAlerts, false), Ct));
        await Tell();
        await Change(db => db.Set<ShopSettings>().ExecuteUpdateAsync(s => s.SetProperty(x => x.OffersStockAlerts, true), Ct));
        await Change(db => db.Set<ShopProduct>().ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PublishStatus.Draft), Ct));
        await Tell();
        await Change(db => db.Set<ShopProduct>().ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PublishStatus.Published), Ct));

        // Nor from a site that is closed: the address in the message would open nothing.
        await SetStatus(TenantStatus.Suspended);
        await Tell();
        (await Queue()).ShouldBeEmpty();
        (await Alerts()).Count.ShouldBe(1);
        await SetStatus(TenantStatus.Active);
        await Tell();
        (await Queue()).Count.ShouldBe(1);

        await SetStock(gone, 0);
        await AskFor(gone, Waiting);
        site.Clock.Advance(StockAlertDispatcher.Lifetime + TimeSpan.FromHours(1));
        await SetStock(gone, 2);
        await Tell();
        (await Alerts()).ShouldBeEmpty();
        (await Queue()).Count.ShouldBe(1);

        Task SetStatus(TenantStatus status) =>
            Change(db => db.Set<Tenant>().Where(t => t.Id == _tenant).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, status), Ct));
    }

    [Fact]
    [Trait("Feature", "F-SHP-55")]
    public async Task StockAlert_IsNotThereWhenSwitchedOffOrInAnotherShop()
    {
        NextNoon();
        await OpenClothingShop();
        await AddCoat();
        var gone = await SizeOf("Red", "42");
        await AskFor(gone, Waiting);
        var form = await AlertForm();
        var (address, tenant) = (_address, _tenant);

        // The size of one shop means nothing in another one.
        await OpenClothingShop();
        await AddCoat();
        (await PostAlert(await AlertForm(), gone, Waiting)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Alerts()).ShouldBeEmpty();
        (await Status($"/shop/v/{gone:N}")).ShouldBe(HttpStatusCode.NotFound);

        _address = await Fabric();
        (await Status("/shop/p/velvet")).ShouldBe(HttpStatusCode.OK);
        (await Status("/shop/p/velvet/alert")).ShouldBe(HttpStatusCode.NotFound);
        (await Html("/shop/p/velvet")).ShouldNotContain("/alert");

        (_address, _tenant) = (address, tenant);
        await Change(db => db.Set<ShopSettings>().ExecuteUpdateAsync(s => s.SetProperty(x => x.OffersStockAlerts, false), Ct));
        (await Status("/shop/p/coat/alert")).ShouldBe(HttpStatusCode.NotFound);
        (await PostAlert(form, gone, "09123334456")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Html("/shop/p/coat")).ShouldNotContain("/alert");

        async Task<string> Fabric()
        {
            (var site, _tenant) = await AddTenant(Vertical.FabricShop);
            _kind = null;
            await AddProduct(await AddCategory("Curtain"), "Velvet", p => p.Variants[0].Stock = "0");
            return site;
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-55")]
    public async Task StockAlert_GoesWithItsSize()
    {
        await OpenClothingShop();
        await AddCoat();
        await AskFor(await SizeOf("Red", "42"), Waiting);

        await Change(async db =>
        {
            db.RemoveRange(await db.Set<ShopProductVariant>().Where(v => v.SizeName == "42").ToListAsync(Ct));
            await db.SaveChangesAsync(Ct);
        });

        (await Alerts()).ShouldBeEmpty();
    }

    private Task Tell() => site.App.Services.GetRequiredService<StockAlertDispatcher>().RunAsync(Ct);

    private async Task<List<StockAlert>> Alerts()
    {
        List<StockAlert> alerts = [];
        await Change(async db => alerts = await db.Set<StockAlert>().AsNoTracking().ToListAsync(Ct));
        return alerts;
    }

    /// <returns>Its token.</returns>
    private async Task<string> AlertForm(string slug = "coat") =>
        Regex.Match(await Html($"/shop/p/{slug}/alert"), "name=\"token\" value=\"([^\"]+)\"").Groups[1].Value;

    /// <returns>Where the visitor is sent.</returns>
    private async Task<string> AskFor(Guid variant, string mobile) =>
        (await PostAlert(await AlertForm(), variant, mobile)).Headers.Location!.OriginalString;

    private Task<HttpResponseMessage> PostAlert(
        string token,
        Guid? variant,
        string mobile,
        string? website = null,
        string? origin = null,
        string slug = "coat",
        string address = "203.0.113.76")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{_address}/shop/p/{slug}/alert")
        {
            Content = new FormUrlEncodedContent(
            [
                new("token", token), new("Input.VariantId", $"{variant}"), new("Input.Mobile", mobile), new("website", website ?? string.Empty),
            ]),
        };
        request.Headers.Add("Origin", origin ?? _address);
        request.Headers.Add(RemoteAddressFilter.Header, address);
        return Send(request, cart: null);
    }
}
