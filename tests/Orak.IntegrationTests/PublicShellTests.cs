using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Services;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-PUB-01")]
public sealed partial class PublicShellTests
{
    // Nothing here may need the database.
    private const string Unreachable = "Server=127.0.0.1,1;User Id=x;Password=x;Connect Timeout=1;TrustServerCertificate=true";
    private const string SiteName = "Sweet <b>&</b> Sons";
    private const string UnknownHost = "http://unknown.example.ir";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static WebApplicationFactory<PublicHost> App() => WebHosts.Host<PublicHost>(Unreachable, "Production", builder =>
    {
        new KnownHost(new SiteProfile(SiteName)).AddTo(builder);
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, Throwing>());
    });

    [Fact]
    public async Task KnownHost_PageHasTheThemeLayoutWithTheEncodedSiteName()
    {
        await using var app = App();

        var html = await app.CreateClient().GetStringAsync("/", Ct);

        html.ShouldContain("<header class=\"site-header\">");
        html.ShouldContain("<footer class=\"site-footer\">");
        html.ShouldContain("/themes/orak-base/theme.css?v=");
        html.ShouldContain("Sweet &lt;b&gt;&amp;&lt;/b&gt; Sons</title>");
        html.ShouldNotContain("<b>");
        Regex.Count(html, "<h1").ShouldBe(1);
    }

    // In time for the first drawing, and the same page for everybody, because it may be kept for the next visitor.
    [Fact]
    [Trait("Feature", "F-CNT-24")]
    public async Task KnownHost_CanBeSwitchedToDark_WithoutTheServerKnowing()
    {
        await using var app = App();

        var html = await app.CreateClient().GetStringAsync("/", Ct);

        Regex.IsMatch(html[..html.IndexOf("</head>", StringComparison.Ordinal)], "<script src=\"/js/theme\\.js[^>]*\"></script>").ShouldBeTrue();
        html.ShouldContain("<html lang=\"fa\" dir=\"rtl\">");
        Regex.Count(html, "data-theme-switch").ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-CNT-01")]
    public async Task KnownHost_WithALogo_ShowsItInPlaceOfTheName()
    {
        var logo = new MediaImage(Guid.Parse("0193b7c0-0000-7000-8000-0000000000ff"), 300, 100, string.Empty);
        await using var app = WebHosts.Host<PublicHost>(
            Unreachable, configure: new KnownHost(new SiteProfile(SiteName, Logo: logo)).AddTo);

        var html = await app.CreateClient().GetStringAsync("/", Ct);

        html.ShouldContain(
            "src=\"/media/0193b7c00000700080000000000000ff/thumb\" width=\"300\" height=\"100\" "
            + "alt=\"Sweet &lt;b&gt;&amp;&lt;/b&gt; Sons\"");
    }

    [Fact]
    [Trait("Feature", "F-PLT-14")]
    public async Task Footer_NothingChosenForTheCredit_SaysTheDefaultWithoutALink()
    {
        await using var app = App();

        var html = WebUtility.HtmlDecode(await app.CreateClient().GetStringAsync("/", Ct));

        Regex.IsMatch(html, "<p class=\"site-footer__credit\">[^<]* ORAK</p>").ShouldBeTrue();
        html.ShouldNotContain("<a class=\"site-footer__credit\"");
    }

    [Fact]
    [Trait("Feature", "F-PLT-14")]
    public async Task Footer_CreditOfThePlatform_IsEncodedAndALinkThatSearchEnginesDoNotCount()
    {
        var credit = new FooterCredit("Made by <b>ORAK</b>", "https://example.ir/?a=1&b=\"2");
        await using var app = WebHosts.Host<PublicHost>(
            Unreachable, configure: new KnownHost(new SiteProfile(SiteName), credit).AddTo);

        var html = await app.CreateClient().GetStringAsync("/", Ct);

        html.ShouldContain(
            "<a class=\"site-footer__credit\" href=\"https://example.ir/?a=1&amp;b=&quot;2\" rel=\"nofollow noopener\">"
            + "Made by &lt;b&gt;ORAK&lt;/b&gt;</a>");
    }

    [Theory]
    [Trait("Feature", "F-SHP-17")]
    [InlineData(0, 0, "/icon.svg?v=8a1c2b-53")]
    [InlineData(300, 100, "/icon.svg?v=8a1c2b-53")]
    [InlineData(300, 280, "/media/0193b7c00000700080000000000000ff/thumb")]
    public async Task Tab_ShowsTheLogoOrTheFirstLetterInTheColourOfTheSite(int width, int height, string icon)
    {
        var logo = width == 0 ? null : new MediaImage(Guid.Parse("0193b7c0-0000-7000-8000-0000000000ff"), width, height, string.Empty);
        await using var app = WebHosts.Host<PublicHost>(
            Unreachable, configure: new KnownHost(new SiteProfile("<Sweet", Logo: logo, PrimaryColor: "#8a1c2b")).AddTo);
        var client = app.CreateClient();

        (await client.GetStringAsync("/", Ct)).ShouldContain($"<link rel=\"icon\" href=\"{icon}\">");

        var drawn = await client.GetAsync("/icon.svg?v=8a1c2b-53", Ct);
        drawn.Content.Headers.ContentType!.MediaType.ShouldBe("image/svg+xml");
        drawn.Headers.CacheControl!.ToString().ShouldContain("immutable");
        var svg = await drawn.Content.ReadAsStringAsync(Ct);
        svg.ShouldContain("fill=\"#8a1c2b\"");
        svg.ShouldContain(">S</text>");
        (await client.GetAsync("/icon.svg?v=other", Ct)).Headers.CacheControl!.NoCache.ShouldBeTrue();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/products")]
    [InlineData("/__test/throw")]
    public async Task UnknownHost_AnyPath_IsTheSameGeneric404(string path)
    {
        await using var app = App();

        var response = await app.CreateClient().GetAsync(UnknownHost + path, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex"]);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        var html = await response.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("<html lang=\"fa\" dir=\"rtl\">");
        html.ShouldNotContain("Sweet");
        html.ShouldNotContain("unknown.example.ir");
    }

    [Fact]
    public async Task UnknownHost_StillServesTheFilesOfTheAppAndTheHealthProbe()
    {
        await using var app = App();
        var client = app.CreateClient();

        (await client.GetAsync(UnknownHost + "/css/site.css", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync(UnknownHost + "/health/live", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("http://localhost/", HttpStatusCode.OK)]
    [InlineData("http://localhost/missing", HttpStatusCode.NotFound)]
    [InlineData("http://localhost/css/site.css", HttpStatusCode.OK)]
    [InlineData("http://localhost/__test/throw", HttpStatusCode.InternalServerError)]
    [InlineData(UnknownHost, HttpStatusCode.NotFound)]
    public async Task EveryResponse_CarriesTheSecurityHeaders(string url, HttpStatusCode status)
    {
        await using var app = App();

        var response = await app.CreateClient().GetAsync(url, Ct);

        response.StatusCode.ShouldBe(status);
        string Header(string name) => response.Headers.GetValues(name).ShouldHaveSingleItem();
        Header("Content-Security-Policy").ShouldBe(
            "default-src 'self'; img-src 'self' data:; style-src 'self'; script-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'");
        Header("X-Content-Type-Options").ShouldBe("nosniff");
        Header("Referrer-Policy").ShouldBe("strict-origin-when-cross-origin");
        Header("Permissions-Policy").ShouldBe("camera=(), microphone=(), geolocation=()");
        response.Headers.Contains("Strict-Transport-Security").ShouldBeFalse();
    }

    [Fact]
    public async Task HttpsResponse_AsksForHttpsFromThenOn()
    {
        await using var app = App();

        var response = await app.CreateClient().GetAsync("https://localhost/", Ct);

        response.Headers.GetValues("Strict-Transport-Security").ShouldBe(["max-age=31536000"]);
    }

    [Fact]
    public async Task Page_ItsStylesheetsAndFonts_NameNoOtherHostAndNoInlineCode()
    {
        await using var app = App();
        var client = app.CreateClient();
        var html = await client.GetStringAsync("/", Ct);

        html.ShouldNotContain("<style");
        Regex.Replace(html, "<script src=\"[^\"]*\"></script>", string.Empty).ShouldNotContain("<script");
        html.ShouldNotContain(" style=");

        // The canonical address is absolute, and nothing is loaded from it.
        html = html.Replace("<link rel=\"canonical\" href=\"http://localhost/\">", string.Empty);
        var addresses = Address().Matches(html).Select(m => m.Groups["url"].Value).ToList();
        addresses.Count(a => a.Contains(".css")).ShouldBe(2);
        foreach (var address in addresses.Where(a => !a.StartsWith('#')))
        {
            address.ShouldStartWith("/");
            address.ShouldNotStartWith("//");
            var response = await client.GetAsync(address, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, address);
            if (address.Contains(".css"))
            {
                (await response.Content.ReadAsStringAsync(Ct)).ShouldNotContain("//");
            }
        }
    }

    [GeneratedRegex("""\b(href|src)="(?<url>[^"]*)["]""")]
    private static partial Regex Address();

    private sealed class Throwing : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Run(context => context.Request.Path == "/__test/throw"
                ? throw new InvalidOperationException("boom")
                : Results.NotFound().ExecuteAsync(context));
        };
    }
}
