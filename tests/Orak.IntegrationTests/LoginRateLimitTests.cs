using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Domain;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-IDN-03")]
public sealed class LoginRateLimitTests(SqlServerFixture sql)
{
    private const string Proxy = "10.0.0.1";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LoginPath_EleventhRequestInAMinute_IsRefusedWithAPersianPage()
    {
        var logs = Directory.CreateTempSubdirectory("orak-test-").FullName;

        await using (var cms = await CmsApp.StartAsync(sql, Path.Combine(logs, "log-.json"), loginLimit: null))
        {
            var client = Client(cms, "203.0.113.7");
            var token = Token(await client.GetStringAsync(LoginPath, Ct));
            for (var request = 2; request <= 10; request++)
            {
                (await Post(client, token, "09129999999")).StatusCode.ShouldBe(HttpStatusCode.OK, $"request {request}");
            }

            var response = await Post(client, token, "09129999999");
            var html = await response.Content.ReadAsStringAsync(Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
            response.Content.Headers.ContentType!.ToString().ShouldBe("text/html; charset=utf-8");
            response.Headers.CacheControl!.NoStore.ShouldBeTrue();
            response.Headers.RetryAfter!.Delta!.Value.ShouldBeInRange(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
            html.ShouldContain("<html lang=\"fa\" dir=\"rtl\">");
            html.ShouldContain("تعداد درخواست‌ها زیاد است");
            (await cms.LoginEntries()).Count.ShouldBe(9);
        }

        var lines = await File.ReadAllLinesAsync(Directory.GetFiles(logs).ShouldHaveSingleItem(), Ct);
        var line = lines.Where(l => l.Contains("rejected by the rate limit", StringComparison.Ordinal))
            .ShouldHaveSingleItem();
        line.ShouldContain("\"@l\":\"Warning\"");
        line.ShouldNotContain("203.0.113.7");
    }

    [Fact]
    public async Task LoginPost_Refused_IsNeitherAuditedNorCounted()
    {
        await using var cms = await CmsApp.StartAsync(sql, loginLimit: 3);
        var client = cms.Client();
        var token = Token(await client.GetStringAsync(LoginPath, Ct));
        var statuses = new List<HttpStatusCode>();

        for (var i = 0; i < 8; i++)
        {
            statuses.Add((await Post(client, token, Mobile)).StatusCode);
        }

        statuses.Take(2).ShouldAllBe(s => s == HttpStatusCode.OK);
        statuses.Skip(2).ShouldAllBe(s => s == HttpStatusCode.TooManyRequests);
        (await cms.LoginEntries()).Count.ShouldBe(2);
        var user = await cms.Query(db => db.Set<ApplicationUser>().AsNoTracking().SingleAsync(Ct));
        user.AccessFailedCount.ShouldBe(2);
        user.LockoutEnd.ShouldBeNull();
    }

    [Fact]
    public async Task OtherPaths_AreNotLimited()
    {
        await using var cms = await CmsApp.StartAsync(sql, loginLimit: 1);
        var client = cms.Client();
        await client.GetAsync(LoginPath, Ct);
        (await client.GetAsync(LoginPath, Ct)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        for (var i = 0; i < 3; i++)
        {
            (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
            (await client.GetAsync("/css/site.css", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await client.GetAsync("/health/live", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await client.PostAsync(LogoutPath, new FormUrlEncodedContent([]), Ct)).StatusCode
                .ShouldBe(HttpStatusCode.BadRequest);
        }
    }

    // Other spellings of the path are the same endpoint and share its budget.
    [Theory]
    [InlineData("/account/login/")]
    [InlineData("/Account/Login")]
    [InlineData("/account/login?ReturnUrl=%2F")]
    public async Task LoginPath_OtherSpelling_SharesTheLimit(string path)
    {
        await using var cms = await CmsApp.StartAsync(sql, loginLimit: 1);
        var client = cms.Client();
        await client.GetAsync(LoginPath, Ct);

        (await client.GetAsync(path, Ct)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task LoginPath_EachClientAddress_HasItsOwnBudget()
    {
        await using var cms = await CmsApp.StartAsync(sql, loginLimit: 1);

        (await Get(cms, "203.0.113.1")).ShouldBe(HttpStatusCode.OK);
        (await Get(cms, "203.0.113.2")).ShouldBe(HttpStatusCode.OK);
        (await Get(cms, "203.0.113.1")).ShouldBe(HttpStatusCode.TooManyRequests);

        // The same IPv4 client as a dual-stack socket reports it.
        (await Get(cms, "::ffff:203.0.113.2")).ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Proxy)]
    public async Task LoginPath_ForwardedForFromAnUntrustedSender_DoesNotBuyAFreshBudget(string? trustedProxy)
    {
        await using var cms = await CmsApp.StartAsync(sql, loginLimit: 2, configure: builder =>
        {
            if (trustedProxy is not null)
            {
                builder.UseSetting("TrustedProxies:0", trustedProxy);
            }
        });

        var statuses = new List<HttpStatusCode>();
        for (var i = 1; i <= 4; i++)
        {
            // Loopback, which the framework would trust on its own.
            statuses.Add(await Get(cms, "127.0.0.1", forwardedFor: $"198.51.100.{i}"));
        }

        statuses.ShouldBe(
        [
            HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests,
        ]);
    }

    [Fact]
    public async Task LoginPath_BehindATrustedProxy_LimitsEachForwardedClient()
    {
        await using var cms = await CmsApp.StartAsync(sql, loginLimit: 1, configure: builder =>
            builder.UseSetting("TrustedProxies:0", Proxy));

        (await Get(cms, Proxy, "198.51.100.1")).ShouldBe(HttpStatusCode.OK);
        (await Get(cms, Proxy, "198.51.100.2")).ShouldBe(HttpStatusCode.OK);
        (await Get(cms, Proxy, "198.51.100.1")).ShouldBe(HttpStatusCode.TooManyRequests);

        // Only the hop the proxy added counts: what the client wrote before it does not.
        (await Get(cms, Proxy, "192.0.2.9, 198.51.100.2")).ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task PublicHost_HasNoRateLimiterYet()
    {
        await using var publicApp = WebHosts.Host<PublicHost>(sql.ConnectionString(SqlServerFixture.UniqueName("public")));

        publicApp.Services.GetServices<IConfigureOptions<RateLimiterOptions>>().ShouldBeEmpty();
    }

    // A wrong password, posted with a token already fetched, so that each call is one request.
    private static Task<HttpResponseMessage> Post(HttpClient client, string token, string mobile) =>
        client.PostAsync(
            LoginPath,
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["_handler"] = "login",
                ["__RequestVerificationToken"] = token,
                [MobileField] = mobile,
                [PasswordField] = "wrong-password",
            }),
            Ct);

    private static HttpClient Client(CmsApp cms, string address)
    {
        var client = cms.Client();
        client.DefaultRequestHeaders.Add(RemoteAddressFilter.Header, address);
        return client;
    }

    private static async Task<HttpStatusCode> Get(CmsApp cms, string address, string? forwardedFor = null)
    {
        var client = Client(cms, address);
        if (forwardedFor is not null)
        {
            client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
        }

        return (await client.GetAsync(LoginPath, Ct)).StatusCode;
    }
}
