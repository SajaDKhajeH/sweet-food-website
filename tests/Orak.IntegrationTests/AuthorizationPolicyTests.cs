using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Services;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Security;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

/// <summary>SECURITY.md §3 on the running hosts, with the principals that real sign-ins produce.</summary>
[Trait("Feature", "F-IDN-06")]
public sealed class AuthorizationPolicyTests(SqlServerFixture sql)
{
    private const string UserMobile = "09121110003";

    private static readonly string[] PolicyNames = ["RequireSuperAdmin", "RequireTenantOwner", "RequireTenantStaff"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // No page requires the owner yet, so for that policy this is the check of the endpoint layer.
    [Theory]
    [InlineData(Roles.SuperAdmin, true, false, false)]
    [InlineData(Roles.TenantOwner, false, true, true)]
    [InlineData(Roles.TenantEditor, false, false, true)]
    [InlineData(null, false, false, false)]
    public async Task Policies_ByRole_AllowOnlyTheirRoles(string? role, bool superAdmin, bool owner, bool staff)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var principal = await Principal(cms, probe, role);

        await cms.InScope(async services =>
        {
            var authorization = services.GetRequiredService<IAuthorizationService>();

            (await authorization.AuthorizeAsync(principal, null, "RequireSuperAdmin")).Succeeded.ShouldBe(superAdmin);
            (await authorization.AuthorizeAsync(principal, null, "RequireTenantOwner")).Succeeded.ShouldBe(owner);
            (await authorization.AuthorizeAsync(principal, null, "RequireTenantStaff")).Succeeded.ShouldBe(staff);
        });
    }

    // Role by capability. The unit tests hold the expected values; here both layers must give the same answer, and
    // the counts (hand-counted in SECURITY.md §3) keep two layers that refuse everything from passing.
    [Theory]
    [InlineData(Roles.SuperAdmin, 2)]
    [InlineData(Roles.TenantOwner, 26)]
    [InlineData(Roles.TenantEditor, 8)]
    [InlineData(null, 0)]
    public async Task GuardAndPolicy_EveryPermission_AgreeInACircuit(string? role, int allowed)
    {
        var probe = new SessionProbe();
        await using var cms = await Ready(probe);
        var principal = await Principal(cms, probe, role);

        await cms.InScope(async services =>
        {
            if (role is not null)
            {
                (await services.GetRequiredService<CircuitSession>().StartAsync(principal, Ct)).ShouldBeTrue();
            }

            var guard = services.GetRequiredService<IPermissionGuard>();
            var authorization = services.GetRequiredService<IAuthorizationService>();
            var granted = 0;
            foreach (var permission in Enum.GetValues<Permission>())
            {
                var byGuard = guard.Require(permission).IsSuccess;
                var byPolicy = (await authorization.AuthorizeAsync(principal, null, Permissions.PolicyFor(permission)))
                    .Succeeded;

                byGuard.ShouldBe(byPolicy, permission.ToString());
                granted += byGuard ? 1 : 0;
            }

            granted.ShouldBe(allowed);
        });
    }

    [Theory]
    // The home page is for tenant staff; whoever types the bare address is sent to their own area.
    [InlineData(Roles.SuperAdmin, HttpStatusCode.OK, HttpStatusCode.Redirect)]
    [InlineData(Roles.TenantOwner, HttpStatusCode.NotFound, HttpStatusCode.OK)]
    [InlineData(Roles.TenantEditor, HttpStatusCode.NotFound, HttpStatusCode.OK)]
    public async Task Pages_SignedIn_OpenOnlyToTheirRoles(string role, HttpStatusCode platform, HttpStatusCode home)
    {
        await using var cms = await Ready(new SessionProbe());
        var client = await SignedIn(cms, role);

        (await client.GetAsync("/platform", Ct)).StatusCode.ShouldBe(platform);
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(home);
    }

    // Whether it is missing, of another role or of another tenant, a browser gets the same page.
    [Fact]
    [Trait("Feature", "F-CNT-17")]
    public async Task Pages_NotFound_SayItInWordsWithAWayBack()
    {
        await using var cms = await Ready(new SessionProbe());
        var client = await SignedIn(cms, Roles.TenantOwner);
        async Task<(HttpStatusCode Status, string Text)> Get(string path, string accept)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Accept.ParseAdd(accept);
            var response = await client.SendAsync(request, Ct);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(Ct));
        }

        var missing = await Get("/no/such/page", "text/html");
        missing.Status.ShouldBe(HttpStatusCode.NotFound);
        System.Net.WebUtility.HtmlDecode(missing.Text).ShouldContain("این صفحه پیدا نشد");
        missing.Text.ShouldContain("href=\"/\"");
        (await Get("/platform", "text/html")).ShouldBe(missing);

        // Anything that is not a page stays empty.
        (await Get("/no/such/file", "*/*")).ShouldBe((HttpStatusCode.NotFound, string.Empty));
    }

    [Theory]
    [InlineData("/platform", "/account/login?ReturnUrl=%2Fplatform")]
    [InlineData("/", "/account/login?ReturnUrl=%2F")]
    public async Task Pages_Anonymous_RedirectToLogin(string path, string login)
    {
        await using var cms = await Ready(new SessionProbe());

        var response = await cms.Client().GetAsync(path, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe(login);
    }

    [Theory]
    [InlineData(Roles.SuperAdmin, "/platform")]
    [InlineData(Roles.TenantOwner, "/")]
    [InlineData(Roles.TenantEditor, "/")]
    public async Task Login_ReturnUrlIsTheRoot_LandsOnTheStartPageOfTheRole(string role, string startPage)
    {
        await using var cms = await Ready(new SessionProbe());
        var mobile = await UserWith(cms, role);
        var client = cms.Client();

        var response = await SignIn(client, mobile, returnUrl: "/");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe(startPage);
        (await client.GetAsync(Target(response), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    // ADR-0004: the public host never authorizes anybody.
    [Fact]
    public async Task PublicHost_HasNoPolicyAndItsGuardRefusesEverything()
    {
        await using var cms = await Ready(new SessionProbe());
        await using var publicApp = WebHosts.Host<PublicHost>(
            sql.ConnectionString(SqlServerFixture.UniqueName("policies")));
        await using var scope = publicApp.Services.CreateAsyncScope();

        // Razor Pages registers a provider by itself, so the boundary is that it knows none of the policies.
        var provider = scope.ServiceProvider.GetService<IAuthorizationPolicyProvider>();
        foreach (var name in PolicyNames)
        {
            (provider is null ? null : await provider.GetPolicyAsync(name)).ShouldBeNull(name);
        }

        var guard = scope.ServiceProvider.GetRequiredService<IPermissionGuard>();
        foreach (var permission in Enum.GetValues<Permission>())
        {
            guard.Require(permission).Error.ShouldNotBeNull().Code.ShouldBe("identity.access.denied");
        }

        // The same lookup does find them on the CMS host.
        await cms.InScope(async services =>
        {
            foreach (var name in PolicyNames)
            {
                (await services.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(name))
                    .ShouldNotBeNull(name);
            }
        });
    }

    private Task<CmsApp> Ready(SessionProbe probe) =>
        CmsApp.StartAsync(sql, services: services => services.AddSingleton<IStartupFilter>(probe));

    // Every CMS starts with one SuperAdmin; the others are made here.
    private static async Task<string> UserWith(CmsApp cms, string role)
    {
        if (role == Roles.SuperAdmin)
        {
            return Mobile;
        }

        await cms.CreateUser(UserMobile, role);
        return UserMobile;
    }

    private static async Task<HttpClient> SignedIn(CmsApp cms, string role)
    {
        var mobile = await UserWith(cms, role);
        var client = cms.Client();
        (await SignIn(client, mobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        return client;
    }

    // As authentication leaves it on a request. The login page serves every role and anonymous visitors.
    private static async Task<ClaimsPrincipal> Principal(CmsApp cms, SessionProbe probe, string? role)
    {
        var client = role is null ? cms.Client() : await SignedIn(cms, role);
        (await client.GetAsync(LoginPath, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var principal = probe.User;
        (principal.Identity?.IsAuthenticated ?? false).ShouldBe(role is not null);
        foreach (var candidate in new[] { Roles.SuperAdmin, Roles.TenantOwner, Roles.TenantEditor })
        {
            principal.IsInRole(candidate).ShouldBe(candidate == role);
        }

        return principal;
    }
}
