using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Seeding;
using Orak.Web.Cms;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.WebHosts;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-IDN-02")]
public sealed partial class LoginTests(SqlServerFixture sql)
{
    private const string LoginPath = "/account/login";
    private const string LogoutPath = "/account/logout";
    private const string CookieName = "__Host-orak.auth";

    // What a browser posts: the names the page renders.
    private const string MobileField = "Input.Mobile";
    private const string PasswordField = "Input.Password";
    private const string RememberMeField = "Input.RememberMe";
    private const string Mobile = "09121234567";
    private const string Password = "vlqzkhtwpm";

    // Ten characters, the last four of them Persian digits (escaped so that they stay what they are).
    private const string PersianDigitPassword = "qzkhtw\u06F1\u06F2\u06F3\u06F4";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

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
        html.ShouldNotContain("<!--Blazor:{");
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
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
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
            (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, $"after {elapsed}");
        }

        cms.Clock.Advance(step);
        var response = await client.GetAsync("/", Ct);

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
    [InlineData("/", "/")]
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
    public async Task Logout_Post_ClearsTheCookie()
    {
        await using var cms = await Ready();
        var client = cms.Client();
        await SignIn(client);
        var home = await client.GetStringAsync("/", Ct);
        home.ShouldContain("action=\"/account/logout\"");
        home.ShouldContain("<!--Blazor:{");

        var response = await client.PostAsync(LogoutPath, TokenOnly(home), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe(LoginPath);
        var cookie = AuthCookie(response).ShouldNotBeNull();
        cookie.ShouldStartWith($"{CookieName}=;");
        cookie.ShouldContain("expires=Thu, 01 Jan 1970");
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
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
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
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
    public async Task PublicHost_HasNoSignIn()
    {
        await using var publicApp = Host<PublicHost>(sql.ConnectionString(SqlServerFixture.UniqueName("boundary")));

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

    private async Task<Cms> Ready(string? logPath = null)
    {
        // Starts at the real time: the client's cookie container judges cookie expiry by it.
        var clock = new FakeTimeProvider(TimeProvider.System.GetUtcNow());
        var app = Host<CmsHost>(sql.ConnectionString(SqlServerFixture.UniqueName("login")), configure: builder =>
        {
            if (logPath is not null)
            {
                builder.UseSetting("Logging:FilePath", logPath);
            }

            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock));
        });

        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Database.MigrateAsync(Ct);
        foreach (var seeder in scope.ServiceProvider.GetServices<IDataSeeder>())
        {
            await seeder.SeedAsync(Ct);
        }

        var created = await scope.ServiceProvider.GetRequiredService<SuperAdminCreator>()
            .CreateAsync(Mobile, "Sara Ahmadi", Password, Ct);

        return new Cms(app, clock, created.Value);
    }

    private static async Task<HttpResponseMessage> SignIn(
        HttpClient client,
        string mobile = Mobile,
        string password = Password,
        bool rememberMe = false,
        string? returnUrl = null)
    {
        var url = returnUrl is null ? LoginPath : $"{LoginPath}?ReturnUrl={Uri.EscapeDataString(returnUrl)}";
        var page = await client.GetStringAsync(url, Ct);

        return await client.PostAsync(url, Form(mobile, password, rememberMe, Token(page)), Ct);
    }

    private static FormUrlEncodedContent Form(
        string mobile,
        string password,
        bool rememberMe = false,
        string? token = null)
    {
        var fields = new Dictionary<string, string>
        {
            ["_handler"] = "login",
            [MobileField] = mobile,
            [PasswordField] = password,
        };
        if (rememberMe)
        {
            fields[RememberMeField] = "True";
        }

        if (token is not null)
        {
            fields["__RequestVerificationToken"] = token;
        }

        return new FormUrlEncodedContent(fields);
    }

    private static FormUrlEncodedContent TokenOnly(string page) =>
        new(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(page) });

    private static string Token(string page)
    {
        var field = TokenField().Match(page);
        field.Success.ShouldBeTrue("the page carries no antiforgery token");
        return WebUtility.HtmlDecode(field.Groups["value"].Value);
    }

    private static string? AuthCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.SingleOrDefault(c => c.StartsWith($"{CookieName}=", StringComparison.Ordinal))
            : null;

    // The redirect as a path on this site, or in full when it leads elsewhere.
    private static string Target(HttpResponseMessage response)
    {
        var uri = new Uri(new Uri("https://localhost"), response.Headers.Location.ShouldNotBeNull());
        return uri.Host == "localhost" ? uri.PathAndQuery : uri.ToString();
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"(?<value>[^\"]+)\"")]
    private static partial Regex TokenField();

    private sealed class Cms(WebApplicationFactory<CmsHost> app, FakeTimeProvider clock, Guid superAdminId)
        : IAsyncDisposable
    {
        public FakeTimeProvider Clock => clock;

        public Guid SuperAdminId => superAdminId;

        // HTTPS, because a __Host- cookie is only ever sent over it.
        public HttpClient Client() => app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });

        // Tenant users have no production factory yet (F-PLT-05, F-IDN-07).
        public async Task<Guid> CreateUser(string mobile, string role, bool isActive = true, string password = Password)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            var user = ApplicationUser.CreateSuperAdmin(mobile, "Test User");
            (await users.CreateAsync(user, password)).Succeeded.ShouldBeTrue();
            (await users.AddToRoleAsync(user, role)).Succeeded.ShouldBeTrue();
            db.Entry(user).Property(u => u.TenantId).CurrentValue = Guid.CreateVersion7();
            db.Entry(user).Property(u => u.IsActive).CurrentValue = isActive;
            await db.SaveChangesAsync(Ct);
            return user.Id;
        }

        public async Task<T> Query<T>(Func<OrakDbContext, Task<T>> query)
        {
            await using var scope = app.Services.CreateAsyncScope();
            return await query(scope.ServiceProvider.GetRequiredService<OrakDbContext>());
        }

        public Task<List<AuditLog>> LoginEntries() => Query(db => db.Set<AuditLog>()
            .AsNoTracking()
            .Where(a => a.Action.StartsWith("User.Login"))
            .ToListAsync(Ct));

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }
}
