using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.Web.Cms;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.LoginForm;
using static Orak.IntegrationTests.Infrastructure.WebHosts;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-IDN-02")]
public sealed class LoginTests(SqlServerFixture sql)
{
    // Ten characters, the last four of them Persian digits (escaped so that they stay what they are).
    private const string PersianDigitPassword = "qzkhtw\u06F1\u06F2\u06F3\u06F4";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<CmsApp> Ready(string? logPath = null, Action<IServiceCollection>? services = null) =>
        CmsApp.StartAsync(sql, logPath, services);

    [Fact]
    public async Task LoginPage_Anonymous_IsStaticRightToLeftFormWithAntiforgery()
    {
        await using var cms = await Ready();

        var response = await cms.Client().GetAsync(LoginPath, Ct);
        var html = await response.Content.ReadAsStringAsync(Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("<html lang=\"fa\" dir=\"rtl\">");
        html.ShouldContain("method=\"post\"");
        html.ShouldContain("name=\"__RequestVerificationToken\"");
        html.ShouldContain($"name=\"{MobileField}\"");
        html.ShouldContain($"name=\"{PasswordField}\"");
        html.ShouldContain($"name=\"{RememberMeField}\"");
        html.ShouldContain("value=\"True\"");
        html.ShouldContain("autocomplete=\"username\"");
        html.ShouldContain("autocomplete=\"current-password\"");
        html.ShouldContain("maxlength=\"32\"");
        html.ShouldContain("maxlength=\"128\"");
        html.ShouldNotContain("<!--Blazor:{");
    }

    // ADR-0004. Over HTTP too: development and a TLS-terminating proxy reach the app that way.
    [Theory]
    [InlineData("https://localhost")]
    [InlineData("http://localhost")]
    public async Task LoginPage_AntiforgeryCookie_HasHostPrefixAndSecureFlags(string baseAddress)
    {
        await using var cms = await Ready();
        var client = cms.Client();
        client.BaseAddress = new Uri(baseAddress);

        var response = await client.GetAsync(LoginPath, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cookie = response.Headers.GetValues("Set-Cookie").ShouldHaveSingleItem()
            .Split("; ").Select(p => p.ToLowerInvariant()).ToList();
        cookie[0].ShouldStartWith("__host-orak.antiforgery=");
        cookie.ShouldContain("secure");
        cookie.ShouldContain("httponly");
        cookie.ShouldContain("samesite=lax");
        cookie.ShouldContain("path=/");
        cookie.ShouldNotContain(p => p.StartsWith("domain=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LoginPost_WithoutAntiforgeryToken_IsRefused()
    {
        await using var cms = await Ready();
        var client = cms.Client();
        await client.GetAsync(LoginPath, Ct);

        var response = await client.PostAsync(LoginPath, Form(Mobile, Password), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        AuthCookie(response).ShouldBeNull();
    }

    [Fact]
    public async Task HomePage_Anonymous_RedirectsToLoginWithReturnUrl()
    {
        await using var cms = await Ready();

        var response = await cms.Client().GetAsync("/", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe("/account/login?ReturnUrl=%2F");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignIn_Cookie_HasHostPrefixAndSecureFlags(bool rememberMe)
    {
        await using var cms = await Ready();
        var client = cms.Client();

        var response = await SignIn(client, rememberMe: rememberMe);

        var cookie = AuthCookie(response).ShouldNotBeNull().Split("; ").Select(p => p.ToLowerInvariant()).ToList();
        cookie.ShouldContain("secure");
        cookie.ShouldContain("httponly");
        cookie.ShouldContain("samesite=lax");
        cookie.ShouldContain("path=/");
        cookie.ShouldNotContain(p => p.StartsWith("domain=", StringComparison.Ordinal));
        cookie.Any(p => p.StartsWith("expires=", StringComparison.Ordinal)).ShouldBe(rememberMe);
        (await client.GetAsync("/platform", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Session_IdleForEightHours_IsRejected(bool rememberMe)
    {
        await using var cms = await Ready();
        var client = cms.Client();
        await SignIn(client, rememberMe: rememberMe);

        cms.Clock.Advance(TimeSpan.FromHours(8) + TimeSpan.FromMinutes(1));

        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Session_ActiveForFourteenDays_IsRejected(bool rememberMe)
    {
        await using var cms = await Ready();
        var client = cms.Client();
        await SignIn(client, rememberMe: rememberMe);

        // Each step is past half of the sliding lifetime, so every request renews the cookie.
        var step = TimeSpan.FromHours(5);
        for (var elapsed = step; elapsed < TimeSpan.FromDays(14); elapsed += step)
        {
            cms.Clock.Advance(step);
            (await client.GetAsync("/platform", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, $"after {elapsed}");
        }

        cms.Clock.Advance(step);
        var response = await client.GetAsync("/platform", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AuthCookie(response).ShouldNotBeNull().ShouldStartWith($"{CookieName}=;");
    }

    [Theory]
    [InlineData("09129999999", Password)]
    [InlineData("not-a-number", Password)]
    [InlineData(Mobile, "wrong-password")]
    [InlineData("09120000000", Password)]
    [InlineData("", "")]
    public async Task Login_Failure_ShowsTheSameMessageAndSignsNobodyIn(string mobile, string password)
    {
        await using var cms = await Ready();
        await cms.CreateUser("09120000000", Roles.TenantEditor, isActive: false);

        var response = await SignIn(cms.Client(), mobile, password);
        var html = await response.Content.ReadAsStringAsync(Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("شماره موبایل یا گذرواژه نادرست است.");
        AuthCookie(response).ShouldBeNull();
        if (password.Length > 0)
        {
            html.ShouldNotContain(password);
        }
    }

    [Fact]
    public async Task Login_PasswordWithPersianDigits_SucceedsOnlyAsTyped()
    {
        await using var cms = await Ready();
        await cms.CreateUser("09120000001", Roles.TenantOwner, password: PersianDigitPassword);

        var converted = await SignIn(cms.Client(), "09120000001", "qzkhtw1234");
        var exact = await SignIn(cms.Client(), "09120000001", PersianDigitPassword);

        converted.StatusCode.ShouldBe(HttpStatusCode.OK);
        AuthCookie(converted).ShouldBeNull();
        exact.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AuthCookie(exact).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(Roles.SuperAdmin, "/platform")]
    [InlineData(Roles.TenantOwner, "/")]
    [InlineData(Roles.TenantEditor, "/")]
    public async Task Login_Success_RedirectsByRole(string role, string path)
    {
        await using var cms = await Ready();
        var mobile = role == Roles.SuperAdmin ? Mobile : "09120000002";
        if (role != Roles.SuperAdmin)
        {
            await cms.CreateUser(mobile, role);
        }

        var client = cms.Client();
        var response = await SignIn(client, mobile);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe(path);
        (await client.GetAsync(path, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/platform?tab=plans", "/platform?tab=plans")]
    [InlineData("/", "/platform")]
    [InlineData("/?x=1", "/platform")]
    [InlineData("/#x", "/platform")]
    [InlineData("https://evil.example", "/platform")]
    [InlineData("//evil.example", "/platform")]
    [InlineData("/\\evil.example", "/platform")]
    [InlineData("/\t/evil.example", "/platform")]
    [InlineData("evil", "/platform")]
    [InlineData("", "/platform")]
    public async Task Login_ReturnUrl_IsHonouredOnlyWhenLocal(string returnUrl, string expected)
    {
        await using var cms = await Ready();

        var response = await SignIn(cms.Client(), returnUrl: returnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe(expected);
    }

    [Theory]
    [InlineData("\u06F0\u06F9\u06F1\u06F2\u06F1\u06F2\u06F3\u06F4\u06F5\u06F6\u06F7")]
    [InlineData("+98 912 123 4567")]
    public async Task Login_OtherSpellingOfTheMobile_SignsIn(string mobile)
    {
        await using var cms = await Ready();

        var response = await SignIn(cms.Client(), mobile);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Theory]
    [InlineData(Roles.TenantOwner)]
    [InlineData(Roles.TenantEditor)]
    public async Task PlatformArea_TenantUser_IsNotFound(string role)
    {
        await using var cms = await Ready();
        await cms.CreateUser("09120000003", role);
        var client = cms.Client();
        await SignIn(client, "09120000003");

        var response = await client.GetAsync("/platform", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PlatformArea_RefusedRequest_IsLoggedAtWarningWithoutTheQuery()
    {
        var logs = Directory.CreateTempSubdirectory("orak-test-").FullName;
        Guid userId;

        await using (var cms = await Ready(Path.Combine(logs, "log-.json")))
        {
            userId = await cms.CreateUser("09120000005", Roles.TenantOwner);
            var client = cms.Client();
            await SignIn(client, "09120000005");

            var response = await client.GetAsync("/platform?q=query-marker", Ct);

            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        var lines = await File.ReadAllLinesAsync(Directory.GetFiles(logs).ShouldHaveSingleItem(), Ct);
        var line = lines.Where(l => l.Contains("Forbidden request", StringComparison.Ordinal)).ShouldHaveSingleItem();
        line.ShouldContain("\"@l\":\"Warning\"");
        line.ShouldContain($"\"UserId\":\"{userId}\"");
        line.ShouldContain("\"Path\":\"/platform\"");
        line.ShouldNotContain("query-marker");
        line.ShouldNotContain("09120000005");
    }

    [Theory]
    [InlineData(33, 10)]
    [InlineData(11, 129)]
    public async Task Login_OverLongInput_FailsWithoutHashingAndIsAudited(int mobileLength, int passwordLength)
    {
        var hasher = new CountingHasher();
        await using var cms = await Ready(services: services =>
            services.AddSingleton<IPasswordHasher<ApplicationUser>>(hasher));
        var password = new string('v', passwordLength);
        hasher.Calls = 0;

        // A known mobile, padded with separators when it is the mobile that is too long.
        var response = await SignIn(cms.Client(), Mobile.PadRight(mobileLength), password);
        var html = await response.Content.ReadAsStringAsync(Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("شماره موبایل یا گذرواژه نادرست است.");
        html.ShouldNotContain(password);
        AuthCookie(response).ShouldBeNull();
        hasher.Calls.ShouldBe(0);
        var entry = (await cms.LoginEntries()).ShouldHaveSingleItem();
        entry.Action.ShouldBe("User.LoginFailed");
        entry.EntityId.ShouldBeNull();
        entry.DetailsJson.ShouldBe("""{"reason":"input_too_long"}""");

        // The counter is on the login path: an attempt within the caps is hashed.
        await SignIn(cms.Client(), Mobile, "wrong-password");
        hasher.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Login_MobileAtTheCap_SignsIn()
    {
        await using var cms = await Ready();

        var response = await SignIn(cms.Client(), Mobile.PadRight(32));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Login_PasswordAtTheCap_SignsIn()
    {
        await using var cms = await Ready();
        var password = new string('v', 128);
        await cms.CreateUser("09120000006", Roles.TenantEditor, password: password);

        var response = await SignIn(cms.Client(), "09120000006", password);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Logout_Post_ClearsTheCookie()
    {
        await using var cms = await Ready();
        var client = cms.Client();
        await SignIn(client);
        var home = await client.GetStringAsync("/platform", Ct);
        home.ShouldContain("action=\"/account/logout\"");
        home.ShouldContain("<!--Blazor:{");

        var response = await client.PostAsync(LogoutPath, TokenOnly(home), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe(LoginPath);
        var cookie = AuthCookie(response).ShouldNotBeNull();
        cookie.ShouldStartWith($"{CookieName}=;");
        cookie.ShouldContain("expires=Thu, 01 Jan 1970");
        (await client.GetAsync("/platform", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Logout_WithoutAntiforgeryTokenOrByGet_KeepsTheSession()
    {
        await using var cms = await Ready();
        var client = cms.Client();
        await SignIn(client);

        var forged = await client.PostAsync(LogoutPath, new FormUrlEncodedContent([]), Ct);
        var get = await client.GetAsync(LogoutPath, Ct);

        forged.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        get.IsSuccessStatusCode.ShouldBeFalse();
        (await client.GetAsync("/platform", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(Roles.SuperAdmin)]
    [InlineData(Roles.TenantOwner)]
    public async Task Login_Success_IsAuditedWithTheUserAsActor(string role)
    {
        await using var cms = await Ready();
        var mobile = role == Roles.SuperAdmin ? Mobile : "09120000004";
        var userId = role == Roles.SuperAdmin ? cms.SuperAdminId : await cms.CreateUser(mobile, role);

        await SignIn(cms.Client(), mobile);

        var entry = (await cms.LoginEntries()).ShouldHaveSingleItem();
        entry.Action.ShouldBe("User.LoginSucceeded");
        entry.EntityType.ShouldBe(nameof(ApplicationUser));
        entry.EntityId.ShouldBe(userId);
        entry.ActorUserId.ShouldBe(userId);
        entry.TenantId.ShouldBeNull();
        entry.DetailsJson.ShouldBe("{}");
        var user = await cms.Query(db => db.Set<ApplicationUser>().SingleAsync(u => u.Id == userId, Ct));
        user.LastLoginAt.ShouldNotBeNull().ShouldBe(cms.Clock.GetUtcNow(), TimeSpan.FromMilliseconds(1));
        user.UpdatedBy.ShouldBe(userId);
    }

    [Theory]
    [InlineData("09129999999", Password, "unknown_account", false)]
    [InlineData("not-a-number", Password, "unknown_account", false)]
    [InlineData(Mobile, "wrong-password", "wrong_password", true)]
    [InlineData("09120000000", Password, "inactive", true)]
    public async Task Login_Failure_IsAuditedAndLoggedWithoutPersonalData(
        string mobile,
        string password,
        string reason,
        bool isKnown)
    {
        var logs = Directory.CreateTempSubdirectory("orak-test-").FullName;
        Guid inactive;
        Guid superAdmin;
        List<AuditLog> entries;

        await using (var cms = await Ready(Path.Combine(logs, "log-.json")))
        {
            inactive = await cms.CreateUser("09120000000", Roles.TenantEditor, isActive: false);
            superAdmin = cms.SuperAdminId;

            await SignIn(cms.Client(), mobile, password);
            entries = await cms.LoginEntries();
        }

        var entry = entries.ShouldHaveSingleItem();
        entry.Action.ShouldBe("User.LoginFailed");
        entry.EntityType.ShouldBe(nameof(ApplicationUser));
        entry.EntityId.ShouldBe(isKnown ? (mobile == Mobile ? superAdmin : inactive) : null);
        entry.ActorUserId.ShouldBeNull();
        entry.TenantId.ShouldBeNull();
        entry.DetailsJson.ShouldBe($$"""{"reason":"{{reason}}"}""");

        var log = await File.ReadAllTextAsync(Directory.GetFiles(logs).ShouldHaveSingleItem(), Ct);
        log.ShouldContain("Login failed");
        log.ShouldNotContain(password);
        log.ShouldNotContain(mobile);
    }

    [Fact]
    public async Task Login_Failures_ProduceIdenticalPages()
    {
        await using var cms = await Ready();
        await cms.CreateUser("09120000000", Roles.TenantEditor, isActive: false);
        var pages = new List<string>();

        foreach (var (mobile, password) in new[]
        {
            ("09129999999", Password),
            ("not-a-number", Password),
            (Mobile, "wrong-password"),
            ("09120000000", Password),
        })
        {
            var response = await SignIn(cms.Client(), mobile, password);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            pages.Add(WithoutPerRequestValues(await response.Content.ReadAsStringAsync(Ct)));
        }

        pages.ShouldAllBe(page => page == pages[0]);
    }

    [Fact]
    public async Task Session_SecurityStampChanged_IsRejectedAtTheNextCheck()
    {
        await using var cms = await Ready();
        var client = cms.Client();
        await SignIn(client);

        await cms.ChangeSecurityStamp(cms.SuperAdminId);
        cms.Clock.Advance(cms.SecurityStampInterval + TimeSpan.FromMinutes(1));
        var response = await client.GetAsync("/", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    // Kestrel refuses a non-ASCII header value and the test server does not, so the check is made here.
    // The return URL is given escaped and unescaped below, so that it reaches the query as Persian text.
    [Theory]
    [InlineData("/%D8%AF%D8%B3%D8%AA%D9%87")]
    [InlineData("/platform?q=%D8%AF%D8%B3%D8%AA%D9%87")]
    public async Task Login_NonAsciiLocalReturnUrl_SetsOnlyHeadersKestrelAccepts(string escaped)
    {
        await using var cms = await Ready(services: services => services.PostConfigure<CookieAuthenticationOptions>(
            IdentityConstants.ApplicationScheme,
            options =>
            {
                var redirect = options.Events.OnRedirectToReturnUrl;
                options.Events.OnRedirectToReturnUrl = async context =>
                {
                    await redirect(context);
                    if (context.Response.Headers.Location.ToString().Any(c => !char.IsAscii(c)))
                    {
                        throw new InvalidOperationException("Invalid non-ASCII character in header.");
                    }
                };
            }));

        var response = await SignIn(cms.Client(), returnUrl: Uri.UnescapeDataString(escaped));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.NonValidated["Location"].ToString().ShouldAllBe(c => char.IsAscii(c));
        Target(response).ShouldBe(escaped);
    }

    [Fact]
    public async Task PublicHost_HasNoSignIn()
    {
        await using var publicApp = Host<PublicHost>(
            sql.ConnectionString(SqlServerFixture.UniqueName("boundary")), configure: KnownHost.Use);

        var response = await publicApp.CreateClient().GetAsync(LoginPath, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Razor Pages registers the provider by itself, so the boundary is that it knows no scheme.
        var schemes = publicApp.Services.GetService<IAuthenticationSchemeProvider>();
        (schemes is null ? [] : await schemes.GetAllSchemesAsync()).ShouldBeEmpty();
        await using var scope = publicApp.Services.CreateAsyncScope();
        scope.ServiceProvider.GetService<SignInManager<ApplicationUser>>().ShouldBeNull();
        scope.ServiceProvider.GetRequiredService<ICurrentUser>().ShouldBeOfType<AnonymousCurrentUser>();
    }

    [Fact]
    public async Task CurrentUser_OutsideASignedInRequest_IsNobody()
    {
        await using var cms = Host<CmsHost>(sql.ConnectionString(SqlServerFixture.UniqueName("nobody")));
        await using var scope = cms.Services.CreateAsyncScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();

        var current = scope.ServiceProvider.GetRequiredService<ICurrentUser>();

        // As in an operator command, then as in a request without a session.
        current.ShouldBeOfType<HttpCurrentUser>();
        current.UserId.ShouldBeNull();
        current.IsInRole(Roles.SuperAdmin).ShouldBeFalse();

        accessor.HttpContext = new DefaultHttpContext();
        current.UserId.ShouldBeNull();
        current.IsInRole(Roles.SuperAdmin).ShouldBeFalse();
        accessor.HttpContext = null;
    }
}
