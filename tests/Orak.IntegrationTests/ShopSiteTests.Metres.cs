using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.IntegrationTests;

/// <summary>What the server gives the tape measure and the guide of lengths (METRE-PICKER.md), and what it checks itself.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-42")]
    public async Task Metres_HaveATapeMeasure_AndPiecesAndTheCartHaveNot()
    {
        var velvet = await AddOrderable();
        await AddProduct(await AddCategory("Tools"), "Scissors", p =>
        {
            p.SaleUnit = SaleUnit.Piece;
            p.QuantityStep = "1";
        });

        var html = await Html("/shop/p/velvet");
        html.ShouldContain("<canvas");
        html.ShouldContain("چند متر می‌خواهید؟");
        html.ShouldContain("data-all=\"موجودی همین ۱۰ متر است.\"");
        Regex.Matches(html, "value=\"([0-9.]+)\" data-quick").Select(m => m.Groups[1].Value).ShouldBe(["1", "1.5", "2", "3", "5"]);
        html.IndexOf("/js/tape.js", StringComparison.Ordinal).ShouldBeLessThan(html.IndexOf("/js/quantity.js", StringComparison.Ordinal));
        html.ShouldNotContain(" style=");

        // Less comes first, which is on the right, where the tape begins.
        html.IndexOf("data-change=\"-1\"", StringComparison.Ordinal).ShouldBeLessThan(html.IndexOf("data-change=\"1\"", StringComparison.Ordinal));

        foreach (var other in new[] { await Html("/shop/p/scissors"), await Read("/cart", $"{velvet:N}-2") })
        {
            other.ShouldContain("data-quantity");
            other.ShouldNotContain("<canvas");
            other.ShouldNotContain("tape.js");
            other.ShouldNotContain("length-guide");
        }
    }

    [Theory]
    [Trait("Feature", "F-SHP-42")]
    [InlineData("۲/۵")]
    [InlineData("۲٫۵ متر")]
    public async Task Cart_TakesAQuantityAsPeopleWriteIt(string typed)
    {
        var velvet = await AddOrderable();

        var added = await Post("Add", null, ("variant", $"{velvet:N}"), ("quantity", typed));

        added.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Cookie(added).ShouldBe($"{velvet:N}-2.5");
    }

    [Theory]
    [Trait("Feature", "F-SHP-43")]
    [InlineData("پرده", "Curtain")]
    [InlineData("رومیزی، پرده", "Curtain Tablecloth")]
    [InlineData("مانتو و شومیز", "Garment")]
    [InlineData("رویه مبل", "Garment Curtain Tablecloth")]
    [InlineData(null, "Garment Curtain Tablecloth")]
    public async Task Guide_AsksWhatTheFabricIsFor(string? usage, string topics)
    {
        await EnableOrdering();
        await AddProduct(await AddCategory("Fabrics"), "Linen", p => p.UsageText = usage);

        var html = await Html("/shop/p/linen");

        Regex.Matches(html, "data-topic=\"([A-Za-z]+)\"").Select(m => m.Groups[1].Value).ShouldBe(topics.Split(' '));
        Regex.Count(html, "name=\"guide-topic\"").ShouldBe(topics.Contains(' ', StringComparison.Ordinal) ? topics.Split(' ').Length : 0);
        Regex.Count(html, "<button[^>]*data-guide-open[^>]* hidden>").ShouldBe(1);
        html.ShouldNotContain("<select");
    }

    [Fact]
    [Trait("Feature", "F-SHP-43")]
    public async Task Guide_KnowsTheFabric_AndOffersTheOtherColours()
    {
        await EnableOrdering();
        await SaveSettings();
        await AddProduct(await AddCategory("Fabrics"), "Linen", p =>
        {
            (p.UsageText, p.WidthCm) = ("پیراهن مردانه", "140");
            p.Variants =
            [
                new() { ColorName = "Blue", ColorHex = "#0000ff", Stock = "2" },
                new() { ColorName = "Red", Stock = "30" },
                new() { ColorName = "Green", Stock = "0" },
            ];
        });

        var html = await Html("/shop/p/linen");
        var guide = Regex.Match(html, "<dialog class=\"guide\".*?</dialog>", RegexOptions.Singleline).Value;

        guide.ShouldContain("data-price=\"185000\" data-min=\"1\" data-step=\"0.5\" data-available=\"2\"");
        guide.ShouldContain("data-width=\"140\"");
        guide.ShouldContain("data-color=\"#0000ff\"");
        guide.ShouldNotContain("name=\"guide-width\"");

        // What the fabric is for comes first.
        Regex.Match(guide, "name=\"guide-garment\" value=\"([A-Za-z]+)\"[^>]* checked").Groups[1].Value.ShouldBe("MensShirt");

        // Another colour that is there.
        Regex.Matches(guide, "color=([0-9a-f]{32})\"[^>]* data-available=\"30\"").Count.ShouldBe(1);
        guide.ShouldNotContain("Green");
        guide.ShouldContain("href=\"#ask\"");
        html.ShouldContain("id=\"ask\"");

        await AddProduct(await AddCategory("Others"), "Wool");
        (await Html("/shop/p/wool")).ShouldContain("name=\"guide-width\"");
    }

    [Fact]
    [Trait("Feature", "F-SHP-44")]
    public async Task Guide_FollowsThePanel_AndIsNotWorthAnErrorPage()
    {
        await EnableOrdering();
        await AddProduct(await AddCategory("Fabrics"), "Linen");

        async Task Save(Action<LengthGuideInput> change) => await InTenant(async s =>
        {
            var guides = s.GetRequiredService<LengthGuideService>();
            var input = (await guides.GetAsync(Ct)).Value;
            change(input);
            return await guides.SaveAsync(input, Ct);
        });

        await Save(g => (g.Garments[0].IsShown, g.Garments[1].Narrow, g.Garments[1].Wide, g.PatternPercent) = (false, "3.3", "2.2", "12"));
        var html = await Html("/shop/p/linen");
        html.ShouldNotContain("value=\"Blouse\"");
        html.ShouldContain("value=\"ShortCoat\" data-narrow=\"3.3\" data-wide=\"2.2\"");
        html.ShouldContain("data-pattern=\"12\"");

        // Such as before the migration was run.
        site.Commands.BreakOn = "[LengthGuides]";
        try
        {
            (await Html("/shop/p/linen")).ShouldContain("value=\"Blouse\"");
        }
        finally
        {
            site.Commands.BreakOn = null;
        }

        await Save(g => g.Garments.ForEach(garment => garment.IsShown = false));
        (await Html("/shop/p/linen")).ShouldNotContain("data-topic=\"Garment\"");
        await Save(g => g.IsShown = false);
        html = await Html("/shop/p/linen");
        html.ShouldNotContain("guide");
        html.ShouldContain("<canvas");
    }
}
