using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-IDN-05")]
public sealed class TenantSessionEdgeTests(SqlServerFixture sql)
{
    private const string UserMobile = "09121110001";
    private const string OtherMobile = "09121110002";

    private static readonly TimeSpan JustBefore = TimeSpan.FromSeconds(290);
    private static readonly TimeSpan JustAfter = TimeSpan.FromSeconds(310);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<CmsApp> Ready(SessionProbe probe, string? logPath = null) =>
        CmsApp.StartAsync(sql, logPath, services => services.AddSingleton<IStartupFilter>(probe));

    private static async Task<HttpClient> SignedIn(CmsApp cms, string mobile = UserMobile)
    {
        var client = cms.Client();
        (await SignIn(client, mobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        return client;
    }

    private static async Task<ClaimsPrincipal> Principal(CmsApp cms, SessionProbe probe, string mobile = UserMobile)
    {
        var client = await SignedIn(cms, mobile);
        (await client.GetAsync("/", Ct)).IsSuccessStatusCode.ShouldBeTrue();
        return probe.User;
    }

    private static ClaimsPrincipal WithTenantClaim(ClaimsPrincipal principal, string? value)
    {
        var identity = ((ClaimsIdentity)principal.Identity.ShouldNotBeNull()).Clone();
        identity.RemoveClaim(identity.FindFirst("tenant_id"));
        if (value is not null)
        {
            identity.AddClaim(new Claim("tenant_id", value));
        }

        return new ClaimsPrincipal(identity);
    }

    private static async Task ShouldBeRefused(IServiceProvider services, ClaimsPrincipal principal)
    {
        (await services.GetRequiredService<CircuitSession>().StartAsync(principal, Ct)).ShouldBeFalse();
        services.GetRequiredService<ITenantContext>().IsResolved.ShouldBeFalse();
        services.GetRequiredService<ICurrentUser>().UserId.ShouldBeNull();
    }

    [Fact]
    public async Task Request_ChangeAfterAnEarlierCheck_EndsWithinFiveMinutes()
    {
        await using var cms = await Ready(new SessionProbe());
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var client = await SignedIn(cms);
        cms.Clock.Advance(JustAfter);
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await cms.UpdateUser(userId, u => u.IsActive, false);
        cms.Clock.Advance(JustBefore);
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        cms.Clock.Advance(JustAfter - JustBefore);
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Session_TenantWithoutARow_HasNoContextAndIsRefused()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        await cms.CreateUser(UserMobile, Roles.TenantOwner, tenantId: Guid.NewGuid());
        var client = await SignedIn(cms);

        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        probe.TenantId.ShouldBeNull();
        var principal = probe.User;
        await cms.InScope(s => ShouldBeRefused(s, principal));

        cms.Clock.Advance(JustAfter);
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Session_TenantRoleWithoutATenant_HasNoContextAndIsRefused()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner);
        await cms.UpdateUser(userId, u => u.TenantId, null);
        var client = await SignedIn(cms);

        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        probe.TenantId.ShouldBeNull();
        var principal = probe.User;
        await cms.InScope(s => ShouldBeRefused(s, principal));

        cms.Clock.Advance(JustAfter);
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("")]
    [InlineData("another-tenant")]
    [InlineData(null)]
    public async Task Circuit_ClaimThatDiffersFromTheAccount_IsRefused(string? claim)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var other = await cms.CreateTenant();
        var principal = WithTenantClaim(await Principal(cms, probe), claim == "another-tenant" ? other.ToString() : claim);

        await cms.InScope(s => ShouldBeRefused(s, principal));
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("")]
    public async Task Request_UnreadableTenantClaim_HasNoContextAndIsRefusedAtTheNextCheck(string claim)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var ticket = cms.Ticket(await SignIn(cms.Client(), UserMobile));
        var forged = new AuthenticationTicket(
            WithTenantClaim(ticket.Principal, claim), ticket.Properties, ticket.AuthenticationScheme);
        var (client, cookie) = cms.ClientWith(forged);
        client.DefaultRequestHeaders.Add("Cookie", cookie);

        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        probe.TenantId.ShouldBeNull();

        cms.Clock.Advance(JustAfter);
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    // AC1 and MULTITENANCY.md §2: nothing the caller sends chooses the tenant.
    [Fact]
    public async Task Request_ForgedTenantIdFromTheCaller_IsIgnored()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var other = await cms.CreateTenant();
        var client = await SignedIn(cms);
        client.DefaultRequestHeaders.Add("tenant_id", other.ToString());
        client.DefaultRequestHeaders.Add("X-Tenant-Id", other.ToString());

        (await client.GetAsync($"/?tenantId={other}&tenant_id={other}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        probe.TenantId.ShouldBe(await cms.TenantOf(userId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Circuit_ReconnectedAsNobodyOrSomeoneElse_EndsAndStaysOver(bool asNobody)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        await cms.CreateUser(OtherMobile, Roles.TenantOwner);
        var first = await Principal(cms, probe);
        var next = asNobody
            ? new ClaimsPrincipal(new ClaimsIdentity())
            : await Principal(cms, probe, OtherMobile);

        await cms.InScope(async s =>
        {
            var session = s.GetRequiredService<CircuitSession>();
            (await session.StartAsync(first, Ct)).ShouldBeTrue();

            (await session.VerifyAsync(next, Ct)).ShouldBeFalse();
            s.GetRequiredService<ICurrentUser>().UserId.ShouldBeNull();
            (await session.VerifyAsync(first, Ct)).ShouldBeFalse();
            (await session.EnsureValidAsync(first, Ct)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task CircuitHandler_SessionRefused_ProcessesNothingAndSendsToLogin()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var principal = await Principal(cms, probe);

        await cms.InScope(async s =>
        {
            var navigation = new RecordingNavigation();
            var handler = Handler(s, navigation, principal);
            var processed = 0;
            var activity = handler.CreateInboundActivityHandler(_ =>
            {
                processed++;
                return Task.CompletedTask;
            });
            await handler.OnCircuitOpenedAsync(null!, Ct);
            await handler.OnConnectionUpAsync(null!, Ct);
            await activity(null!);
            processed.ShouldBe(1);
            navigation.Visited.ShouldBeEmpty();

            await cms.UpdateUser(userId, u => u.IsActive, false);
            cms.Clock.Advance(JustAfter);
            await activity(null!);
            await activity(null!);

            processed.ShouldBe(1);
            navigation.Visited.ShouldBe([("/account/login", true)]);

            // A new connection asks again, in case the redirect was lost with the old one.
            await handler.OnConnectionUpAsync(null!, Ct);
            navigation.Visited.Count.ShouldBe(2);
        });
    }

    [Fact]
    public async Task CircuitHandler_ReconnectedAsNobody_ProcessesNothing()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var principal = await Principal(cms, probe);

        await cms.InScope(async s =>
        {
            var navigation = new RecordingNavigation();
            var handler = Handler(s, navigation, principal);
            var processed = false;
            await handler.OnCircuitOpenedAsync(null!, Ct);

            SetUser(s, new ClaimsPrincipal(new ClaimsIdentity()));
            await handler.CreateInboundActivityHandler(_ =>
            {
                processed = true;
                return Task.CompletedTask;
            })(null!);

            processed.ShouldBeFalse();
            navigation.Visited.ShouldBe([("/account/login", true)]);
        });
    }

    [Fact]
    public async Task Logs_RefusedSessionsAndRequestLines_CarryNoPersonalData()
    {
        const string name = "Sentinel Person";
        const string marker = "sentinel-query-value";
        var persian = string.Concat(UserMobile.Select(c => (char)(0x06F0 + c - '0')));
        var logs = Directory.CreateTempSubdirectory("orak-test-").FullName;
        Guid userId;

        var probe = new SessionProbe();
        await using (var cms = await Ready(probe, Path.Combine(logs, "log-.json")))
        {
            userId = await cms.CreateUser(UserMobile, Roles.TenantOwner, displayName: name);
            var client = await SignedIn(cms);
            (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            var principal = probe.User;
            await client.GetAsync($"/account/login?ReturnUrl=%2F&m={UserMobile}&x={marker}", Ct);
            await client.GetAsync($"/lookup/{UserMobile}", Ct);
            await client.GetAsync($"/lookup/%2B98{UserMobile[1..]}", Ct);
            await client.GetAsync($"/lookup/{Uri.EscapeDataString(persian)}", Ct);

            await cms.UpdateUser(userId, u => u.IsActive, false);
            await cms.InScope(s => ShouldBeRefused(s, principal));
            await cms.InScope(async s =>
                (await s.GetRequiredService<CircuitSession>().StartAsync(new ClaimsPrincipal(), Ct)).ShouldBeFalse());
            cms.Clock.Advance(JustAfter);
            (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        }

        var text = await File.ReadAllTextAsync(Directory.GetFiles(logs).ShouldHaveSingleItem(), Ct);
        var rejections = text.Split('\n')
            .Where(l => l.Contains("Session rejected for user", StringComparison.Ordinal))
            .ToList();
        rejections.Count.ShouldBeGreaterThanOrEqualTo(2);
        rejections.ShouldAllBe(l => l.Contains($"\"UserId\":\"{userId}\"", StringComparison.Ordinal)
            && l.Contains("\"Reason\":\"inactive\"", StringComparison.Ordinal));
        text.ShouldContain("\"RequestPath\":\"/account/login\"");
        text.ShouldContain("/lookup/0912***0001");
        text.ShouldNotContain(UserMobile[1..]);
        text.ShouldNotContain(persian[1..]);
        text.ShouldNotContain(marker);
        text.ShouldNotContain(name);
        text.ShouldNotContain(Password);
    }

    [Fact]
    public async Task PublicRequest_IsLoggedWithoutItsQueryString()
    {
        var logs = Directory.CreateTempSubdirectory("orak-test-").FullName;

        await using (var app = WebHosts.Host<PublicHost>(
            "Server=unused;Database=unused",
            configure: b => b.UseSetting("Logging:FilePath", Path.Combine(logs, "log-.json"))))
        {
            (await app.CreateClient().GetAsync("/health/live?x=sentinel-query-value", Ct))
                .StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var text = await File.ReadAllTextAsync(Directory.GetFiles(logs).ShouldHaveSingleItem(), Ct);
        text.ShouldContain("\"RequestPath\":\"/health/live\"");
        text.ShouldNotContain("sentinel-query-value");
    }

    private static void SetUser(IServiceProvider services, ClaimsPrincipal user) =>
        ((IHostEnvironmentAuthenticationStateProvider)services.GetRequiredService<AuthenticationStateProvider>())
            .SetAuthenticationState(Task.FromResult(new AuthenticationState(user)));

    // The registered handler with a navigation manager that records instead of talking to a browser.
    private static CircuitHandler Handler(IServiceProvider services, NavigationManager navigation, ClaimsPrincipal user)
    {
        SetUser(services, user);
        var type = services.GetServices<CircuitHandler>()
            .Single(h => h.GetType().Name == "TenantCircuitHandler")
            .GetType();
        return (CircuitHandler)ActivatorUtilities.CreateInstance(services, type, navigation);
    }

    private sealed class RecordingNavigation : NavigationManager
    {
        public RecordingNavigation() => Initialize("https://localhost/", "https://localhost/");

        public List<(string Uri, bool ForceLoad)> Visited { get; } = [];

        protected override void NavigateToCore(string uri, NavigationOptions options) =>
            Visited.Add((uri, options.ForceLoad));
    }
}
