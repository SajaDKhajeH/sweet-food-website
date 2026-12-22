using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Services;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-PUB-06")]
public sealed class PublicRateLimitTests
{
    private const string Unreachable = "Server=127.0.0.1,1;User Id=x;Password=x;Connect Timeout=1;TrustServerCertificate=true";
    private const string Proxy = "10.0.0.1";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pages_OverTheLimit_AreRefusedWithAPersianPage()
    {
        await using var app = App(pages: 2, media: 1);
        var client = app.CreateClient();
        (await Status(client, "/")).ShouldBe(HttpStatusCode.OK);
        (await Status(client, "/none")).ShouldBe(HttpStatusCode.NotFound);

        var refused = await client.GetAsync("/", Ct);

        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        refused.Headers.RetryAfter!.Delta!.Value.ShouldBeInRange(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
        refused.Headers.Contains("Content-Security-Policy").ShouldBeTrue();
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("تعداد درخواست‌ها زیاد است");

        // Files of the app and probes go on; images are counted apart.
        (await Status(client, "/css/site.css")).ShouldBe(HttpStatusCode.OK);
        (await Status(client, "/health/live")).ShouldBe(HttpStatusCode.OK);
        (await Status(client, "/media/x/md")).ShouldBe(HttpStatusCode.NotFound);
        (await Status(client, "/media/x/md")).ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Limit_IsPerClientAddress_AndASpoofedHeaderDoesNotHelp()
    {
        await using var app = App(pages: 1, media: 1, builder => builder.UseSetting("TrustedProxies:0", Proxy));

        async Task<HttpStatusCode> Get(string sender, string forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/");
            request.Headers.Add(RemoteAddressFilter.Header, sender);
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            return (await app.CreateClient().SendAsync(request, Ct)).StatusCode;
        }

        (await Get("203.0.113.5", "198.51.100.1")).ShouldBe(HttpStatusCode.OK);
        (await Get("203.0.113.5", "198.51.100.2")).ShouldBe(HttpStatusCode.TooManyRequests);
        (await Get(Proxy, "198.51.100.1")).ShouldBe(HttpStatusCode.OK);
        (await Get(Proxy, "198.51.100.2")).ShouldBe(HttpStatusCode.OK);
        (await Get(Proxy, "198.51.100.1")).ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData("br")]
    [InlineData("gzip")]
    public async Task Pages_AreCompressed(string encoding)
    {
        await using var app = App(pages: 10, media: 10);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(encoding));

        var response = await app.CreateClient().SendAsync(request, Ct);

        response.Content.Headers.ContentEncoding.ShouldBe([encoding]);
        response.Headers.Vary.ShouldContain("Accept-Encoding");
    }

    private static WebApplicationFactory<PublicHost> App(int pages, int media, Action<IWebHostBuilder>? configure = null) =>
        WebHosts.Host<PublicHost>(Unreachable, configure: builder =>
        {
            KnownHost.Use(builder);
            builder.UseSetting("RateLimits:DefaultPerMinutePerIp", $"{pages}");
            builder.UseSetting("RateLimits:MediaPerMinutePerIp", $"{media}");
            builder.ConfigureServices(services => services.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter, RemoteAddressFilter>());
            configure?.Invoke(builder);
        });

    private static async Task<HttpStatusCode> Status(HttpClient client, string path) => (await client.GetAsync(path, Ct)).StatusCode;
}
