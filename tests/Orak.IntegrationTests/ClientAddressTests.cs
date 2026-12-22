using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Orak.IntegrationTests.Infrastructure;
using Orak.SharedKernel.Security;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

/// <summary>Where a request comes from: forwarded headers, and the hash of the address in the audit log.</summary>
[Trait("Feature", "F-IDN-03")]
public sealed class ClientAddressTests(SqlServerFixture sql)
{
    private const string Proxy = "10.0.0.1";
    private const string Unreachable = "Server=127.0.0.1,1;User Id=x;Password=x;Connect Timeout=1;TrustServerCertificate=true";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Proxy)]
    [InlineData("::ffff:10.0.0.1")]
    public async Task ForwardedHeaders_FromATrustedProxy_SetAddressAndSchemeButNotHost(string sender) =>
        (await Echo(Proxy, sender, "198.51.100.1")).ShouldBe("localhost|198.51.100.1|https");

    [Theory]
    [InlineData(null, "127.0.0.1")]
    [InlineData(null, "::1")]
    [InlineData(null, "203.0.113.5")]
    [InlineData(Proxy, "127.0.0.1")]
    [InlineData(Proxy, "10.0.0.2")]
    public async Task ForwardedHeaders_FromAnyoneElse_AreIgnored(string? trustedProxy, string sender) =>
        (await Echo(trustedProxy, sender, "198.51.100.1")).ShouldBe($"localhost|{sender}|http");

    [Fact]
    public async Task ForwardedHeaders_ChainFromATrustedProxy_UsesTheLastHopOnly() =>
        (await Echo(Proxy, Proxy, "192.0.2.9, 198.51.100.1")).ShouldBe("localhost|198.51.100.1|https");

    [Fact]
    public async Task Login_Attempts_StoreTheHashOfTheClientAddress()
    {
        await using var cms = await CmsApp.StartAsync(sql, configure: builder =>
            builder.UseSetting("TrustedProxies:0", Proxy));
        var client = cms.Client();
        client.DefaultRequestHeaders.Add(RemoteAddressFilter.Header, Proxy);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.1");

        await SignIn(client, password: "wrong-password");
        await SignIn(client);

        var expected = IpHash.Compute(WebHosts.IpHashSalt, IPAddress.Parse("198.51.100.1"));
        var entries = await cms.LoginEntries();
        entries.Count.ShouldBe(2);
        entries.ShouldAllBe(a => a.IpHash == expected);
    }

    // As in an operator command: the SuperAdmin of the fixture was created outside any request.
    [Fact]
    public async Task Audit_OutsideARequest_StoresNoAddressHash()
    {
        await using var cms = await CmsApp.StartAsync(sql);

        var entry = await cms.AuditEntry("User.Created");

        entry.IpHash.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("                    ")]
    public async Task Production_WithoutAnAddressHashSalt_DoesNotStart(string salt)
    {
        await using var app = WebHosts.Host<PublicHost>(
            Unreachable,
            "Production",
            b => b.UseSetting("Security:IpHashSalt", salt));

        Should.Throw<OptionsValidationException>(() => app.CreateClient());
    }

    // Answers with what the application was told about the request. No database is involved.
    private static async Task<string> Echo(string? trustedProxy, string sender, string forwardedFor)
    {
        await using var app = WebHosts.Host<PublicHost>(Unreachable, configure: builder =>
        {
            if (trustedProxy is not null)
            {
                builder.UseSetting("TrustedProxies:0", trustedProxy);
            }

            KnownHost.Use(builder);
            builder.ConfigureServices(s => s
                .AddSingleton<IStartupFilter, RemoteAddressFilter>()
                .AddSingleton<IStartupFilter, EchoEndpoint>());
        });
        var request = new HttpRequestMessage(HttpMethod.Get, "/__test/echo");
        request.Headers.Add(RemoteAddressFilter.Header, sender);
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-Host", "evil.example");

        var response = await app.CreateClient().SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(Ct);
    }

    private sealed class EchoEndpoint : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Run(context => context.Response.WriteAsync(
                $"{context.Request.Host}|{context.Connection.RemoteIpAddress}|{context.Request.Scheme}"));
        };
    }
}
