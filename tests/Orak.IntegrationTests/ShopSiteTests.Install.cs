using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Content.Services;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;
using SkiaSharp;

namespace Orak.IntegrationTests;

/// <summary>The site as an app on a phone. What install.js does was tried in a browser.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-PWA-01")]
    public async Task Manifest_DescribesThisShopAndNamesIconsThatExist()
    {
        await SaveLook(null);

        var response = await _client.GetAsync(_address + "/manifest.webmanifest", Ct);

        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/manifest+json");
        response.Headers.CacheControl!.MaxAge.ShouldBe(TimeSpan.FromHours(1));
        using var manifest = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        string Text(string name) => manifest.RootElement.GetProperty(name).GetString()!;
        Text("name").ShouldBe("پارچه‌سرا <b>");
        Text("description").ShouldBe("All fabrics");
        (Text("lang"), Text("dir"), Text("display")).ShouldBe(("fa", "rtl", "standalone"));
        (Text("id"), Text("start_url"), Text("scope")).ShouldBe(("/", "/", "/"));
        (Text("theme_color"), Text("background_color")).ShouldBe(("#8a1c2b", "#ffffff"));

        var icons = manifest.RootElement.GetProperty("icons").EnumerateArray()
            .Select(i => (Src: i.GetProperty("src").GetString()!, Sizes: i.GetProperty("sizes").GetString(), Purpose: i.GetProperty("purpose").GetString()))
            .ToList();
        icons.Select(i => (i.Sizes, i.Purpose)).ShouldBe([("192x192", "any"), ("512x512", "any"), ("512x512", "maskable")]);
        foreach (var icon in icons)
        {
            using var picture = await Picture(icon.Src);
            $"{picture.Width}x{picture.Height}".ShouldBe(icon.Sizes);
        }
    }

    [Fact]
    [Trait("Feature", "F-PWA-02")]
    public async Task AppIcon_IsTheLetterUntilThereIsALogoThatFitsASquare()
    {
        var before = await SaveLook(null);
        var letter = AppleIcon(await Html("/"));
        letter.ShouldBe("/app-icon/180.png?v=8a1c2b-67e");
        using (var icon = await Picture(letter))
        {
            icon.Width.ShouldBe(180);
            icon.GetPixel(0, 0).ShouldBe(new SKColor(0x8A, 0x1C, 0x2B));
            icon.Pixels.ShouldContain(SKColors.White);
        }

        var logo = await AddImage();
        await SaveLook(logo, before);
        var drawn = AppleIcon(await Html("/"));
        drawn.ShouldBe($"/app-icon/180.png?v={logo:N}");
        using (var icon = await Picture(drawn))
        {
            icon.Pixels.ShouldNotContain(new SKColor(0x8A, 0x1C, 0x2B));
        }

        (await _client.GetAsync(_address + "/app-icon/4096.png", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-PWA-01")]
    public async Task TenantInSetup_CannotBeInstalled()
    {
        (_address, _tenant) = await AddTenant(Vertical.FabricShop, TenantStatus.PendingSetup);

        var html = await Html("/");

        html.ShouldNotContain("rel=\"manifest\"");
        html.ShouldNotContain("install");
    }

    [Fact]
    [Trait("Feature", "F-PWA-05")]
    public async Task InstallHint_IsHiddenAtFirstAndNeverOnAPageOfAPurchase()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        await EnableOrdering();
        await InTenant(s => s.GetRequiredService<StorePageService>().SaveAsync(
            null, new StorePageInput { Title = "About", Slug = "about", BodyHtml = "x", Status = PublishStatus.Published }, Ct));

        foreach (var path in new[] { "/", "/shop", "/shop/c/curtain", "/p/about" })
        {
            var html = await Html(path);
            html.ShouldContain("<aside class=\"install\" data-install aria-label=\"نصب سایت روی گوشی\" hidden>", customMessage: path);
            html.ShouldContain("/js/install.js");
            html.ShouldContain("rel=\"manifest\" href=\"/manifest.webmanifest\"");
        }

        // The script is there too: it keeps the browser from laying its own bar over the button.
        foreach (var path in new[] { "/shop/p/velvet", "/cart" })
        {
            var html = await Html(path);
            html.ShouldNotContain("data-install", customMessage: path);
            html.ShouldContain("/js/install.js");
        }
    }

    private static string AppleIcon(string html) => html.Split("rel=\"apple-touch-icon\" href=\"")[1].Split('"')[0];

    private async Task<SKBitmap> Picture(string path)
    {
        var response = await _client.GetAsync(_address + path, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, path);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
        return SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync(Ct));
    }

    /// <param name="before">What was saved last, if anything.</param>
    private Task<SiteSettingsInput> SaveLook(Guid? logo, SiteSettingsInput? before = null) =>
        InTenant(s => s.GetRequiredService<SiteSettingsService>().SaveAsync(
            new SiteSettingsInput
            {
                BusinessName = "پارچه‌سرا <b>",
                PrimaryColor = "#8a1c2b",
                LogoMediaId = logo,
                DefaultSeoDescription = "All fabrics",
                Version = before?.Version,
            },
            Ct));
}
