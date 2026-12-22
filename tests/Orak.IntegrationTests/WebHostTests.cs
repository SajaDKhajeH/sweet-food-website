using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Orak.IntegrationTests.Infrastructure;
using Orak.Persistence;
using Orak.Web.Cms;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.WebHosts;

namespace Orak.IntegrationTests;

public sealed class WebHostTests(SqlServerFixture sql)
{
    private const string Unreachable = "Server=127.0.0.1,1;User Id=x;Password=x;Connect Timeout=1;TrustServerCertificate=true";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string TemporaryDirectory() => Directory.CreateTempSubdirectory("orak-test-").FullName;

    [Fact]
    [Trait("Feature", "F-FND-01")]
    public async Task HealthLive_BothApps_RespondWithoutDatabase()
    {
        await using var publicApp = Host<PublicHost>(Unreachable);
        await using var cms = Host<CmsHost>(Unreachable);

        (await publicApp.CreateClient().GetAsync("/health/live", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await cms.CreateClient().GetAsync("/health/live", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [Trait("Feature", "F-OPS-05")]
    [InlineData("/health/live", HttpStatusCode.OK)]
    [InlineData("/css/site.css", HttpStatusCode.OK)]
    [InlineData("/account/login", HttpStatusCode.InternalServerError)]
    public async Task Cms_EveryResponse_CarriesTheSecurityHeaders(string path, HttpStatusCode status)
    {
        // The login page needs the database, so this is the error page.
        await using var cms = Host<CmsHost>(Unreachable, "Production");
        var response = await cms.CreateClient().GetAsync(path, Ct);

        response.StatusCode.ShouldBe(status);
        string Header(string name) => string.Join(' ', response.Headers.GetValues(name));
        Header("Content-Security-Policy").ShouldSatisfyAllConditions(
            p => p.ShouldContain("script-src 'self';"),
            p => p.ShouldContain("frame-ancestors 'none'"),
            p => p.ShouldNotContain("unsafe-eval"));
        Header("X-Content-Type-Options").ShouldBe("nosniff");
        Header("X-Frame-Options").ShouldBe("DENY");
        Header("X-Robots-Tag").ShouldBe("noindex");
    }

    [Fact]
    [Trait("Feature", "F-FND-08")]
    public async Task HealthReady_ReflectsPendingMigrations()
    {
        var database = SqlServerFixture.UniqueName("ready");
        await sql.ExecuteAsync($"CREATE DATABASE [{database}]");
        await using var app = Host<CmsHost>(sql.ConnectionString(database));
        var client = app.CreateClient();

        (await client.GetAsync("/health/ready", Ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);

        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Database.MigrateAsync(Ct);
        }

        (await client.GetAsync("/health/ready", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Feature", "F-FND-07")]
    public async Task HomePages_AreRightToLeftPersian_WithSelfHostedFont()
    {
        // The CMS needs the database to render: antiforgery uses the shared key ring.
        var connectionString = sql.ConnectionString(SqlServerFixture.UniqueName("home"));
        await using var publicApp = Host<PublicHost>(connectionString, configure: KnownHost.Use);
        await using var cms = Host<CmsHost>(connectionString);
        await using (var scope = cms.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Database.MigrateAsync(Ct);
        }

        // The CMS home page requires sign-in, so the CMS is checked on its login page.
        foreach (var (client, url, text) in new[]
        {
            (publicApp.CreateClient(), "/", "به‌زودی"),
            (cms.CreateClient(), "/account/login", "پنل مدیریت"),
        })
        {
            var html = await client.GetStringAsync(url, Ct);

            html.ShouldContain("<html lang=\"fa\" dir=\"rtl\">");
            html.ShouldContain(text);
            html.ShouldNotContain("https://");
            var font = await client.GetAsync("/fonts/Vazirmatn-variable.woff2", Ct);
            font.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    [Trait("Feature", "F-FND-08")]
    public async Task UnhandledException_ShowsPersianPageWithCorrelationId_AndMasksLogs()
    {
        var log = TemporaryDirectory();
        string body, correlationId;

        await using (var app = Host<PublicHost>(Unreachable, "Production", b =>
        {
            b.UseSetting("Logging:FilePath", Path.Combine(log, "log-.json"));
            KnownHost.Use(b);
            b.ConfigureServices(s => s.AddSingleton<IStartupFilter, ThrowingEndpoint>());
        }))
        {
            var response = await app.CreateClient().GetAsync("/__test/throw", Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
            correlationId = response.Headers.GetValues("X-Correlation-ID").Single();
            body = await response.Content.ReadAsStringAsync(Ct);
        }

        body.ShouldContain("خطایی رخ داد");
        body.ShouldContain(correlationId);
        body.ShouldNotContain("InvalidOperationException");
        body.ShouldNotContain("boom");

        var lines = await File.ReadAllTextAsync(Directory.GetFiles(log).ShouldHaveSingleItem(), Ct);
        lines.ShouldContain(correlationId);
        lines.ShouldContain("boom for 0912***4567");
        lines.ShouldNotContain("09121234567");
    }

    [Theory]
    [Trait("Feature", "F-FND-09")]
    [InlineData("PlatformDomain", "https://orak.localhost")]
    [InlineData("PlatformDomain", "localhost")]
    [InlineData("CmsHost", "cms.example.com")]
    [InlineData("ConnectionStrings:Orak", "")]
    [InlineData("Storage:Root", "")]
    [InlineData("Security:IpHashSalt", "short")]
    [InlineData("Sms:Provider", "SomeProvider")]
    [InlineData("Media:MaxUploadMb", "0")]
    [InlineData("TrustedProxies:0", "not-an-ip")]
    [InlineData("Features:Something", "maybe")]
    public async Task InvalidConfiguration_StopsStartup(string key, string value)
    {
        await using var app = Host<PublicHost>(Unreachable, "Production", b => b.UseSetting(key, value));

        var failure = Should.Throw<Exception>(() => app.CreateClient());

        failure.ShouldBeOfType<OptionsValidationException>();
    }

    private sealed class ThrowingEndpoint : IStartupFilter
    {
        // Registered after the app's own middleware, so the app's exception handling wraps it.
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Run(context => context.Request.Path == "/__test/throw"
                ? throw new InvalidOperationException("boom for 09121234567")
                : Results.NotFound().ExecuteAsync(context));
        };
    }
}
