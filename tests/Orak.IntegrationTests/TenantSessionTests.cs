using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-IDN-05")]
public sealed class TenantSessionTests(SqlServerFixture sql)
{
    private const string UserMobile = "09121110001";
    private const string OtherMobile = "09121110002";

    // Either side of the five minutes a change may take to end a session (AC2). Literals on purpose.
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

    // The principal of a signed-in request, as a circuit opened from that page receives it.
    private static async Task<ClaimsPrincipal> Principal(CmsApp cms, SessionProbe probe, string mobile = UserMobile)
    {
        var client = await SignedIn(cms, mobile);
        (await client.GetAsync("/", Ct)).IsSuccessStatusCode.ShouldBeTrue();
        return probe.User;
    }

    // Posts the form of a page fetched earlier.
    private static Task<HttpResponseMessage> ChangePassword(HttpClient client, string page) => client.PostAsync(
        "/account/change-password",
        new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(page),
            ["_handler"] = "change-password",
            ["Input.Current"] = Password,
            ["Input.New"] = "nzqkxwmbtr",
            ["Input.Repeat"] = "nzqkxwmbtr",
        }),
        Ct);

    [Theory]
    [InlineData(Roles.TenantOwner)]
    [InlineData(Roles.TenantEditor)]
    public async Task Request_TenantUser_HasTheContextOfTheirOwnTenant(string role)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var first = await cms.TenantOf(await cms.CreateUser(UserMobile, role));
        var second = await cms.TenantOf(await cms.CreateUser(OtherMobile, role));
        var firstClient = await SignedIn(cms);
        var secondClient = await SignedIn(cms, OtherMobile);

        (await firstClient.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        probe.TenantId.ShouldBe(first);
        (await secondClient.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        probe.TenantId.ShouldBe(second);
    }

    [Fact]
    public async Task Request_PasswordChange_IsAuditedForTheTenant()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner, mustChangePassword: true);
        var client = await SignedIn(cms);

        var response = await ChangePassword(client, await client.GetStringAsync("/account/change-password", Ct));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await cms.AuditEntry("User.PasswordChanged")).TenantId.ShouldBe(await cms.TenantOf(userId));
    }

    [Fact]
    public async Task Request_LoginPostedOverATenantSession_IsNotTheTenants()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var client = await SignedIn(cms);

        await SignIn(client, UserMobile, "wrong-password");
        probe.TenantId.ShouldBeNull();
        (await SignIn(client, UserMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        probe.TenantId.ShouldBeNull();

        var entries = await cms.LoginEntries();
        entries.Count.ShouldBe(3);
        entries.ShouldAllBe(e => e.TenantId == null);
    }

    [Fact]
    public async Task Request_LogLine_CarriesTheTenant()
    {
        var logs = Directory.CreateTempSubdirectory("orak-test-").FullName;
        Guid tenantId;

        await using (var cms = await Ready(new SessionProbe(), Path.Combine(logs, "log-.json")))
        {
            tenantId = await cms.TenantOf(await cms.CreateUser(UserMobile, Roles.TenantOwner));
            var client = await SignedIn(cms);
            (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var lines = await File.ReadAllLinesAsync(Directory.GetFiles(logs).ShouldHaveSingleItem(), Ct);
        var line = lines.Where(l => l.Contains("\"RequestPath\":\"/\"", StringComparison.Ordinal))
            .ShouldHaveSingleItem();
        line.ShouldContain($"\"TenantId\":\"{tenantId}\"");
    }

    [Theory]
    [InlineData(Change.Deactivated)]
    [InlineData(Change.Suspended)]
    [InlineData(Change.Archived)]
    [InlineData(Change.Moved)]
    public async Task Request_SessionThatMayNotGoOn_EndsWithinFiveMinutes(Change change)
    {
        await using var cms = await Ready(new SessionProbe());
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var client = await SignedIn(cms);

        await Apply(cms, userId, change);

        cms.Clock.Advance(JustBefore);
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        cms.Clock.Advance(JustAfter - JustBefore);
        var response = await client.GetAsync("/", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldStartWith($"{LoginPath}?");
    }

    [Theory]
    [InlineData(TenantStatus.PendingSetup)]
    [InlineData(TenantStatus.Active)]
    public async Task Request_TenantInSetupOrActive_KeepsTheSession(TenantStatus status)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner, tenantStatus: status);
        var client = await SignedIn(cms);

        cms.Clock.Advance(JustAfter);

        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        probe.TenantId.ShouldBe(await cms.TenantOf(userId));
    }

    [Fact]
    public async Task PasswordChange_SuspendedTenant_IsRefusedAtOnce()
    {
        await using var cms = await Ready(new SessionProbe());
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner, mustChangePassword: true);
        var client = await SignedIn(cms);
        var page = await client.GetStringAsync("/account/change-password", Ct);

        await cms.SetTenantStatus(await cms.TenantOf(userId), TenantStatus.Suspended);
        var response = await ChangePassword(client, page);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await cms.Query(db => db.Set<ApplicationUser>().SingleAsync(u => u.Id == userId, Ct)))
            .MustChangePassword.ShouldBeTrue();
    }

    [Theory]
    [InlineData(Roles.TenantOwner)]
    [InlineData(Roles.TenantEditor)]
    public async Task Circuit_Start_EstablishesTheUserAndTheTenant(string role)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var userId = await cms.CreateUser(UserMobile, role);
        var tenantId = await cms.TenantOf(userId);
        var principal = await Principal(cms, probe);

        await cms.InScope(async s =>
        {
            (await s.GetRequiredService<CircuitSession>().StartAsync(principal, Ct)).ShouldBeTrue();

            s.GetRequiredService<ITenantContext>().TenantId.ShouldBe(tenantId);
            var current = s.GetRequiredService<ICurrentUser>();
            current.UserId.ShouldBe(userId);
            current.IsInRole(role).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Circuit_Handler_IsRegistered()
    {
        await using var cms = await Ready(new SessionProbe());

        await cms.InScope(s =>
        {
            s.GetServices<CircuitHandler>().ShouldContain(h => h.GetType().Name == "TenantCircuitHandler");
            return Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(Change.Deactivated)]
    [InlineData(Change.Suspended)]
    [InlineData(Change.Archived)]
    [InlineData(Change.Moved)]
    public async Task Circuit_SessionThatMayNotGoOn_EndsWithinFiveMinutes(Change change)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var principal = await Principal(cms, probe);

        await cms.InScope(async s =>
        {
            var session = s.GetRequiredService<CircuitSession>();
            (await session.StartAsync(principal, Ct)).ShouldBeTrue();

            await Apply(cms, userId, change);

            cms.Clock.Advance(JustBefore);
            (await session.EnsureValidAsync(principal, Ct)).ShouldBeTrue();
            cms.Clock.Advance(JustAfter - JustBefore);
            (await session.EnsureValidAsync(principal, Ct)).ShouldBeFalse();
            s.GetRequiredService<ICurrentUser>().UserId.ShouldBeNull();
        });
    }

    [Theory]
    [InlineData(Change.Deactivated)]
    [InlineData(Change.Suspended)]
    public async Task Circuit_AlreadyRefusedUser_IsRefusedAsItOpensAndOnAReconnect(Change change)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var principal = await Principal(cms, probe);

        await cms.InScope(async s =>
        {
            var connected = s.GetRequiredService<CircuitSession>();
            (await connected.StartAsync(principal, Ct)).ShouldBeTrue();
            await Apply(cms, userId, change);
            (await connected.VerifyAsync(principal, Ct)).ShouldBeFalse();
        });
        await cms.InScope(async s =>
        {
            (await s.GetRequiredService<CircuitSession>().StartAsync(principal, Ct)).ShouldBeFalse();

            s.GetRequiredService<ITenantContext>().IsResolved.ShouldBeFalse();
            s.GetRequiredService<ICurrentUser>().UserId.ShouldBeNull();
        });
    }

    [Fact]
    public async Task Circuit_FourteenDaysAfterSignIn_Ends()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var principal = await Principal(cms, probe);

        await cms.InScope(async s =>
        {
            var session = s.GetRequiredService<CircuitSession>();
            (await session.StartAsync(principal, Ct)).ShouldBeTrue();

            cms.Clock.Advance(TimeSpan.FromDays(14) - TimeSpan.FromMinutes(1));
            (await session.EnsureValidAsync(principal, Ct)).ShouldBeTrue();
            cms.Clock.Advance(TimeSpan.FromMinutes(2));
            (await session.EnsureValidAsync(principal, Ct)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Circuit_ReconnectedAsSomeoneElse_Ends()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        await cms.CreateUser(OtherMobile, Roles.TenantOwner);
        var first = await Principal(cms, probe);
        var second = await Principal(cms, probe, OtherMobile);

        await cms.InScope(async s =>
        {
            var session = s.GetRequiredService<CircuitSession>();
            (await session.StartAsync(first, Ct)).ShouldBeTrue();

            (await session.EnsureValidAsync(second, Ct)).ShouldBeFalse();
            (await session.EnsureValidAsync(first, Ct)).ShouldBeFalse("a session that is over stays over");
        });
    }

    [Fact]
    public async Task SuperAdmin_HasNoTenantContextInARequestOrACircuit()
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var client = cms.Client();
        await SignIn(client);

        (await client.GetAsync("/platform", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        probe.TenantId.ShouldBeNull();
        var principal = probe.User;
        principal.HasClaim(c => c.Type == "tenant_id").ShouldBeFalse();
        await cms.InScope(async s =>
        {
            (await s.GetRequiredService<CircuitSession>().StartAsync(principal, Ct)).ShouldBeTrue();

            s.GetRequiredService<ITenantContext>().IsResolved.ShouldBeFalse();
            s.GetRequiredService<ICurrentUser>().UserId.ShouldBe(cms.SuperAdminId);
        });
    }

    [Fact]
    public async Task ClaimsFactory_AddsTheTenantOnlyToAUserWhoHasOne()
    {
        await using var cms = await Ready(new SessionProbe());
        var userId = await cms.CreateUser(UserMobile, Roles.TenantEditor);
        var tenantId = await cms.TenantOf(userId);

        await cms.InScope(async s =>
        {
            var users = s.GetRequiredService<UserManager<ApplicationUser>>();
            var factory = s.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();

            var tenantUser = (await users.FindByIdAsync(userId.ToString())).ShouldNotBeNull();
            var superAdmin = (await users.FindByIdAsync(cms.SuperAdminId.ToString())).ShouldNotBeNull();

            (await factory.CreateAsync(tenantUser)).FindAll("tenant_id").ShouldHaveSingleItem()
                .Value.ShouldBe(tenantId.ToString());
            (await factory.CreateAsync(superAdmin)).FindAll("tenant_id").ShouldBeEmpty();
        });
    }

    private static async Task Apply(CmsApp cms, Guid userId, Change change)
    {
        switch (change)
        {
            case Change.Deactivated:
                await cms.UpdateUser(userId, u => u.IsActive, false);
                break;
            case Change.Suspended:
                await cms.SetTenantStatus(await cms.TenantOf(userId), TenantStatus.Suspended);
                break;
            case Change.Archived:
                await cms.SetTenantStatus(await cms.TenantOf(userId), TenantStatus.Archived);
                break;
            case Change.Moved:
                await cms.UpdateUser(userId, u => u.TenantId, (Guid?)await cms.CreateTenant());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change), change, "Unknown change.");
        }
    }

    public enum Change
    {
        Deactivated,
        Suspended,
        Archived,
        Moved,
    }
}
