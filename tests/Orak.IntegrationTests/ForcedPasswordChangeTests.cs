using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.Web.Cms;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-IDN-04")]
public sealed partial class ForcedPasswordChangeTests(SqlServerFixture sql)
{
    private const string ChangePath = "/account/change-password";
    private const string CurrentField = "Input.Current";
    private const string NewField = "Input.New";
    private const string RepeatField = "Input.Repeat";

    private const string UserMobile = "09120000010";
    private const string UserName = "Maryam Karimi";
    private const string Temporary = "hbwqzrmfkd";
    private const string Chosen = "nxtpvjgsyc";

    private const string TooShort = "گذرواژه باید دست‌کم ۱۰ حرف باشد.";
    private const string TooLong = "گذرواژه نباید بیش از ۱۲۸ حرف باشد.";
    private const string TooCommon = "این گذرواژه بسیار رایج است.";
    private const string MatchesIdentity = "گذرواژه نباید با شماره موبایل یا نام شما یکسان باشد.";
    private const string SameAsTemporary = "گذرواژه جدید باید با گذرواژه موقت متفاوت باشد.";
    private const string CurrentWrong = "گذرواژه فعلی نادرست است.";
    private const string RepeatMismatch = "گذرواژه جدید و تکرار آن یکسان نیستند.";
    private const string Refused = "تغییر گذرواژه با این نشست ممکن نیست.";
    private const string Failed = "تغییر گذرواژه انجام نشد.";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null)]
    [InlineData("/")]
    [InlineData("/platform?tab=plans")]
    public async Task SignIn_FlaggedUser_EndsOnTheChangePage(string? returnUrl)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();

        var signedIn = await SignIn(client, UserMobile, Temporary, returnUrl: returnUrl);
        var redirected = await client.GetAsync(Target(signedIn), Ct);
        var page = await client.GetAsync(Target(redirected), Ct);

        redirected.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(redirected).ShouldBe(ChangePath);
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await Html(page);
        html.ShouldContain("<html lang=\"fa\" dir=\"rtl\">");
        html.ShouldContain($"name=\"{CurrentField}\"");
        html.ShouldContain("autocomplete=\"current-password\"");
        html.ShouldContain("autocomplete=\"new-password\"");
        html.ShouldContain("maxlength=\"128\"");
        html.ShouldContain("action=\"/account/logout\"");
        html.ShouldNotContain("<!--Blazor:{");
    }

    [Theory]
    [InlineData(Roles.SuperAdmin, "/platform")]
    [InlineData(Roles.SuperAdmin, "/")]
    [InlineData(Roles.TenantOwner, "/")]
    [InlineData(Roles.TenantEditor, "/no-such-page")]
    [InlineData(Roles.TenantEditor, "/account/login")]
    [InlineData(Roles.SuperAdmin, "/PLATFORM")]
    [InlineData(Roles.SuperAdmin, "/platform/")]
    [InlineData(Roles.SuperAdmin, "https://localhost//platform")]
    [InlineData(Roles.TenantOwner, "/Account/Login")]
    [InlineData(Roles.TenantOwner, "/account/change-password-other")]
    [InlineData(Roles.TenantOwner, "/healthz")]
    public async Task Get_FlaggedUser_IsRedirectedToTheChangePage(string role, string path)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Flagged(cms, role);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);

        var get = await client.GetAsync(path, Ct);
        var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, path), Ct);

        get.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(get).ShouldBe(ChangePath);
        head.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(head).ShouldBe(ChangePath);
    }

    [Theory]
    [InlineData("POST", "/_blazor/negotiate?negotiateVersion=1")]
    [InlineData("GET", "/_blazor")]
    [InlineData("GET", "/_blazor/initializers")]
    [InlineData("POST", "/")]
    [InlineData("POST", "/account/login")]
    [InlineData("GET", "/_BLAZOR/negotiate")]
    [InlineData("HEAD", "/_blazor")]
    [InlineData("POST", "/_blazor/disconnect")]
    [InlineData("POST", "/_Blazor/negotiate/?negotiateVersion=1")]
    [InlineData("POST", "https://localhost//_blazor/negotiate?negotiateVersion=1")]
    [InlineData("OPTIONS", "/")]
    [InlineData("OPTIONS", "/account/change-password")]
    [InlineData("PUT", "/account/change-password")]
    [InlineData("DELETE", "/account/logout")]
    [InlineData("PATCH", "/platform")]
    public async Task OtherRequests_FlaggedUser_AreForbidden(string method, string path)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Flagged(cms, Roles.SuperAdmin);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("/account/change-password/")]
    [InlineData("/Account/Change-Password")]
    public async Task ChangePage_OtherSpelling_IsServedWithoutARedirectLoop(string path)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);

        var response = await client.GetAsync(path, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Html(response)).ShouldContain($"name=\"{CurrentField}\"");
    }

    // An endpoint added later is closed unless someone marks it: this list has to be changed on purpose.
    [Fact]
    public async Task Endpoints_OpenBeforeThePasswordChange_AreTheChangePageLogoutAndAssets()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var open = new List<string>();

        await cms.InScope(provider =>
        {
            open.AddRange(provider.GetRequiredService<EndpointDataSource>().Endpoints
                .OfType<RouteEndpoint>()
                .Where(e => e.Metadata.GetMetadata<AllowBeforePasswordChangeAttribute>() is not null)
                .Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/')));
            return Task.CompletedTask;
        });

        // Static assets are the ones with a file name.
        open.Where(route => !Path.HasExtension(route)).Distinct().Order(StringComparer.Ordinal)
            .ShouldBe(["/account/change-password", "/account/logout"]);
        open.ShouldContain("/css/site.css");
    }

    [Fact]
    public async Task ChangePageAssetsAndHealth_FlaggedUser_StillLoad()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        var html = await client.GetStringAsync(ChangePath, Ct);

        var assets = Asset().Matches(html).Select(m => "/" + m.Groups["url"].Value.TrimStart('/')).ToList();
        assets.Add("/fonts/Vazirmatn-variable.woff2");

        // Two style sheets, three scripts and the font.
        assets.Count.ShouldBeGreaterThanOrEqualTo(6);
        foreach (var asset in assets)
        {
            (await client.GetAsync(asset, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, asset);
        }

        (await client.GetAsync("/health/live", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var ready = await client.GetAsync("/health/ready", Ct);
        ready.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Logout_FlaggedUser_EndsTheSession()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        var page = await client.GetStringAsync(ChangePath, Ct);

        var response = await client.PostAsync(LogoutPath, TokenOnly(page), Ct);
        var afterwards = await client.GetAsync("/", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe(LoginPath);
        Target(afterwards).ShouldStartWith($"{LoginPath}?");
    }

    [Fact]
    public async Task Restriction_AfterTheSecurityStampIsRevalidated_StillHolds()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);

        cms.Clock.Advance(cms.SecurityStampInterval + TimeSpan.FromMinutes(1));
        var revalidated = await client.GetAsync("/", Ct);
        var next = await client.GetAsync("/", Ct);

        // A renewed cookie shows that the principal was built anew.
        AuthCookie(revalidated).ShouldNotBeNull();
        cms.Ticket(revalidated).Principal.HasClaim(c => c.Type == PasswordChangeService.MustChangePasswordClaim)
            .ShouldBeTrue();
        Target(revalidated).ShouldBe(ChangePath);
        Target(next).ShouldBe(ChangePath);
    }

    [Theory]
    [Trait("Feature", "F-IDN-01")]
    [InlineData("POST", "/_blazor/negotiate?negotiateVersion=1")]
    [InlineData("GET", "/_BLAZOR")]
    [InlineData("POST", "/_blazor/negotiate/?negotiateVersion=1")]
    public async Task Circuit_WithoutASession_IsRefused(string method, string path)
    {
        await using var cms = await CmsApp.StartAsync(sql);

        var response = await cms.Client().SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Fact]
    public async Task UnflaggedUser_IsNotRestrictedAndLeavesTheChangePage()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var client = cms.Client();
        await SignIn(client);

        var home = await client.GetAsync("/platform", Ct);
        var circuit = await client.PostAsync("/_blazor/negotiate?negotiateVersion=1", null, Ct);
        var change = await client.GetAsync(ChangePath, Ct);

        home.StatusCode.ShouldBe(HttpStatusCode.OK);
        circuit.StatusCode.ShouldBe(HttpStatusCode.OK);
        change.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(change).ShouldBe("/platform");
    }

    [Fact]
    public async Task ChangePage_Anonymous_RedirectsToLogin()
    {
        await using var cms = await CmsApp.StartAsync(sql);

        var response = await cms.Client().GetAsync(ChangePath, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe("/account/login?ReturnUrl=%2Faccount%2Fchange-password");
    }

    [Fact]
    public async Task ChangePost_UnflaggedUser_ChangesNothing()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var client = cms.Client();
        await SignIn(client);
        var page = await client.GetStringAsync("/account/login", Ct);
        var hash = (await User(cms, cms.SuperAdminId)).PasswordHash;

        var response = await client.PostAsync(ChangePath, HandMade(Token(page), Password, Chosen), Ct);

        AuthCookie(response).ShouldBeNull();
        (await User(cms, cms.SuperAdminId)).PasswordHash.ShouldBe(hash);
        (await cms.Query(db => db.Set<AuditLog>().CountAsync(a => a.Action == "User.PasswordChanged", Ct)))
            .ShouldBe(0);
    }

    [Fact]
    public async Task ChangePost_Anonymous_ChangesNothing()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        var page = await client.GetStringAsync("/account/login", Ct);

        var response = await client.PostAsync(ChangePath, HandMade(Token(page), Temporary, Chosen), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldStartWith($"{LoginPath}?");
        await ShouldBeUnchanged(cms, userId);
    }

    [Fact]
    public async Task ChangePost_WithoutAntiforgeryToken_IsRefused()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);

        var response = await client.PostAsync(
            ChangePath,
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["_handler"] = "change-password",
                [CurrentField] = Temporary,
                [NewField] = Chosen,
                [RepeatField] = Chosen,
            }),
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await ShouldBeUnchanged(cms, userId);
    }

    [Theory]
    [InlineData("vlqzkhtwp", TooShort)]
    [InlineData("1234567890", TooCommon)]
    [InlineData(UserMobile, MatchesIdentity)]
    [InlineData("+98 912 000 0010", MatchesIdentity)]
    [InlineData(UserName, MatchesIdentity)]
    [InlineData("maryam karimi", MatchesIdentity)]
    [InlineData("00989120000010", MatchesIdentity)]
    [InlineData("\u06F0\u06F9\u06F1\u06F2\u06F0\u06F0\u06F0\u06F0\u06F0\u06F1\u06F0", MatchesIdentity)]
    [InlineData("\u06F1\u06F2\u06F3\u06F4\u06F5\u06F6\u06F7\u06F8\u06F9\u06F0", TooCommon)]
    public async Task Change_PasswordAgainstThePolicy_IsRejected(string password, string message)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);

        var response = await Change(client, Temporary, password);

        await ShouldBeRejected(response, message, Temporary, password);
        await ShouldBeUnchanged(cms, userId);
        Target(await client.GetAsync("/", Ct)).ShouldBe(ChangePath);
    }

    [Fact]
    public async Task Change_PasswordOver128Characters_IsRejected()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        var password = new string('k', 129);

        var response = await Change(client, Temporary, password);

        await ShouldBeRejected(response, TooLong, Temporary, password);
        await ShouldBeUnchanged(cms, userId);
    }

    [Fact]
    public async Task Change_OwnPersianNameTypedWithArabicLetters_IsRejected()
    {
        // The stored name has Persian yeh and kaf; an Arabic keyboard types the other code points.
        const string Name = "\u0645\u0631\u06CC\u0645 \u06A9\u0631\u06CC\u0645\u06CC";
        const string Typed = "\u0645\u0631\u064A\u0645 \u0643\u0631\u064A\u0645\u064A";
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner, Name);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);

        var response = await Change(client, Temporary, Typed);

        await ShouldBeRejected(response, MatchesIdentity, Temporary, Typed);
        await ShouldBeUnchanged(cms, userId);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(128)]
    public async Task Change_PasswordAtTheLengthLimits_IsAccepted(int length)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        var password = string.Concat(Enumerable.Repeat("vlqzkhtwpm", 13))[..length];

        var response = await Change(client, Temporary, password);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await User(cms, userId)).MustChangePassword.ShouldBeFalse();
        (await SignIn(cms.Client(), UserMobile, password)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Theory]
    [InlineData(Temporary, Temporary, Temporary, SameAsTemporary)]
    [InlineData("wrong-password", Chosen, Chosen, CurrentWrong)]
    [InlineData("", Chosen, Chosen, CurrentWrong)]
    [InlineData(Temporary, Chosen, "another-password", RepeatMismatch)]
    public async Task Change_UnacceptableInput_IsRejected(string current, string chosen, string repeat, string message)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);

        var response = await Change(client, current, chosen, repeat);

        await ShouldBeRejected(response, message, current, chosen, repeat);
        await ShouldBeUnchanged(cms, userId);
    }

    [Fact]
    public async Task Change_AfterFiveWrongCurrentPasswords_IsRefusedWithTheRightOne()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);

        for (var i = 0; i < 5; i++)
        {
            (await Html(await Change(client, "wrong-password", Chosen))).ShouldContain(CurrentWrong);
        }

        var response = await Change(client, Temporary, Chosen);

        await ShouldBeRejected(response, CurrentWrong, Temporary, Chosen);
        await ShouldBeUnchanged(cms, userId);
        (await User(cms, userId)).LockoutEnd.ShouldNotBeNull();
    }

    [Fact]
    public async Task Login_AfterFiveWrongCurrentPasswords_IsRefusedWithTheRightOne()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        for (var i = 0; i < 5; i++)
        {
            await Change(client, "wrong-password", Chosen);
        }

        var response = await SignIn(cms.Client(), UserMobile, Temporary);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AuthCookie(response).ShouldBeNull();
    }

    [Fact]
    public async Task Change_FailuresAtLoginAndOnThePage_CountTogether()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        for (var i = 0; i < 3; i++)
        {
            await SignIn(cms.Client(), UserMobile, "wrong-password");
        }

        await Change(client, "wrong-password", Chosen);
        (await User(cms, userId)).LockoutEnd.ShouldBeNull();
        await Change(client, "wrong-password", Chosen);

        (await User(cms, userId)).LockoutEnd.ShouldNotBeNull();
    }

    [Fact]
    public async Task Change_AccountLockedAtLogin_IsRefusedUntilTheLockEnds()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        for (var i = 0; i < 5; i++)
        {
            await SignIn(cms.Client(), UserMobile, "wrong-password");
        }

        var whileLocked = await Change(client, Temporary, Chosen);

        await ShouldBeRejected(whileLocked, CurrentWrong, Temporary, Chosen);
        await ShouldBeUnchanged(cms, userId);

        // The lock follows the system clock, so it is ended in the database rather than by advancing time.
        await cms.Query(db => db.Set<ApplicationUser>()
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddSeconds(-1)), Ct));
        (await Change(client, Temporary, Chosen)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await User(cms, userId)).MustChangePassword.ShouldBeFalse();
    }

    [Fact]
    public async Task Change_ParallelWrongCurrentPasswords_AreCountedAndLock()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        var posts = new List<Func<Task<HttpResponseMessage>>>();
        for (var i = 0; i < 8; i++)
        {
            posts.Add(await PrepareChange(client, "wrong-password", Chosen));
        }

        var responses = await Task.WhenAll(posts.Select(post => Task.Run(post, Ct)));

        foreach (var response in responses)
        {
            await ShouldBeRejected(response, CurrentWrong, "wrong-password", Chosen);
        }

        (await User(cms, userId)).LockoutEnd.ShouldNotBeNull();
        await ShouldBeUnchanged(cms, userId);
    }

    // The second request runs from start to end while the first is about to write.
    [Fact]
    public async Task Change_OvertakenByAnotherChange_OnlyTheOtherOneTakesEffect()
    {
        var hook = new BeforeCommand();
        await using var cms = await StartWith(hook);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        const string Other = "qdmzrkwvbh";
        var first = await PrepareChange(client, Temporary, Chosen);
        var second = await PrepareChange(client, Temporary, Other);
        HttpStatusCode? overtaking = null;
        hook.Arm(
            command => command.Contains("UPDATE", StringComparison.Ordinal)
                && command.Contains("[PasswordHash]", StringComparison.Ordinal),
            async () => overtaking = (await second()).StatusCode);

        var response = await first();

        overtaking.ShouldBe(HttpStatusCode.Redirect);
        await ShouldBeRejected(response, Failed, Temporary, Chosen);
        await ShouldHaveChangedTo(cms, userId, Other);
    }

    [Fact]
    public async Task Change_SentTwiceAtOnce_ChangesThePasswordOnce()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        string[] chosen = [Chosen, "qdmzrkwvbh"];
        var first = await PrepareChange(client, Temporary, chosen[0]);
        var second = await PrepareChange(client, Temporary, chosen[1]);

        var responses = await Task.WhenAll(Task.Run(first, Ct), Task.Run(second, Ct));

        responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Redirect]);
        var winner = responses[0].StatusCode == HttpStatusCode.Redirect ? 0 : 1;
        await ShouldHaveChangedTo(cms, userId, chosen[winner]);
    }

    [Fact]
    public async Task Change_OtherOpenSession_EndsAtItsNextStampCheck()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Flagged(cms, Roles.TenantOwner);
        var first = cms.Client();
        var second = cms.Client();
        await SignIn(first, UserMobile, Temporary);
        await SignIn(second, UserMobile, Temporary);
        await Change(first, Temporary, Chosen);

        cms.Clock.Advance(cms.SecurityStampInterval + TimeSpan.FromMinutes(1));
        var response = await second.GetAsync("/", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldStartWith($"{LoginPath}?");
    }

    [Theory]
    [InlineData(Roles.TenantOwner, false, "/")]
    [InlineData(Roles.TenantEditor, true, "/")]
    [InlineData(Roles.SuperAdmin, true, "/platform")]
    public async Task Change_AcceptedPassword_LiftsTheRestrictionAndKeepsTheSession(
        string role,
        bool rememberMe,
        string startPage)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, role);
        var client = cms.Client();
        var signedInAt = cms.Clock.GetUtcNow();
        var before = cms.Ticket(await SignIn(client, UserMobile, Temporary, rememberMe));
        cms.Clock.Advance(TimeSpan.FromHours(1));

        var response = await Change(client, Temporary, Chosen);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(response).ShouldBe(startPage);
        var after = cms.Ticket(response);
        after.Properties.Items["orak.signedInAt"].ShouldBe(signedInAt.ToString("O", CultureInfo.InvariantCulture));
        after.Properties.Items["orak.signedInAt"].ShouldBe(before.Properties.Items["orak.signedInAt"]);
        after.Properties.IsPersistent.ShouldBe(rememberMe);
        AuthCookie(response)!.Contains("expires=", StringComparison.OrdinalIgnoreCase).ShouldBe(rememberMe);
        after.Principal.HasClaim(c => c.Type == PasswordChangeService.MustChangePasswordClaim).ShouldBeFalse();

        (await client.GetAsync(startPage, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        cms.Clock.Advance(cms.SecurityStampInterval + TimeSpan.FromMinutes(1));
        (await client.GetAsync(startPage, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, "after the security stamp check");
        (await User(cms, userId)).MustChangePassword.ShouldBeFalse();

        (await SignIn(cms.Client(), UserMobile, Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var again = await SignIn(cms.Client(), UserMobile, Chosen);
        again.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AuthCookie(again).ShouldNotBeNull();
    }

    [Fact]
    public async Task Change_AcceptedPassword_IsAuditedWithoutSecrets()
    {
        var logs = Directory.CreateTempSubdirectory("orak-test-").FullName;
        Guid userId;
        AuditLog entry;

        await using (var cms = await CmsApp.StartAsync(sql, Path.Combine(logs, "log-.json")))
        {
            userId = await Flagged(cms, Roles.TenantOwner);
            var client = cms.Client();
            await SignIn(client, UserMobile, Temporary);

            await Change(client, Temporary, Chosen);

            entry = await cms.AuditEntry("User.PasswordChanged");
        }

        entry.EntityType.ShouldBe(nameof(ApplicationUser));
        entry.EntityId.ShouldBe(userId);
        entry.ActorUserId.ShouldBe(userId);
        entry.DetailsJson.ShouldBe("{}");
        var log = await File.ReadAllTextAsync(Directory.GetFiles(logs).ShouldHaveSingleItem(), Ct);
        log.ShouldContain("Password changed by user");
        log.ShouldNotContain(Temporary);
        log.ShouldNotContain(Chosen);
        log.ShouldNotContain(UserMobile);
    }

    [Fact]
    public async Task Change_SecondSessionOnTheTemporaryPassword_CannotChangeItAgain()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var first = cms.Client();
        var second = cms.Client();
        await SignIn(first, UserMobile, Temporary);
        await SignIn(second, UserMobile, Temporary);
        await Change(first, Temporary, Chosen);
        var hash = (await User(cms, userId)).PasswordHash;

        var response = await Change(second, Chosen, "qdmzrkwvbh");

        await ShouldBeRejected(response, Refused, Chosen, "qdmzrkwvbh");
        (await User(cms, userId)).PasswordHash.ShouldBe(hash);
    }

    [Fact]
    public async Task Change_UserDeactivatedSinceSignIn_IsRefused()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        await cms.Query(db => db.Set<ApplicationUser>()
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false), Ct));

        var response = await Change(client, Temporary, Chosen);

        await ShouldBeRejected(response, Refused, Temporary, Chosen);
        await ShouldBeUnchanged(cms, userId);
    }

    [Fact]
    public async Task Change_AccountRewrittenMeanwhile_FailsAndChangesNothing()
    {
        var hook = new BeforeCommand();
        await using var cms = await StartWith(hook);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        hook.Arm(
            command => command.Contains("UPDATE", StringComparison.Ordinal)
                && command.Contains("[PasswordHash]", StringComparison.Ordinal),
            () => cms.Query(db => db.Set<ApplicationUser>()
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.ConcurrencyStamp, Guid.NewGuid().ToString()), Ct)));

        var response = await Change(client, Temporary, Chosen);

        hook.Hits.ShouldBe(1);
        await ShouldBeRejected(response, Failed, Temporary, Chosen);
        await ShouldBeUnchanged(cms, userId);
    }

    [Fact]
    public async Task Change_AuditCannotBeSaved_LeavesThePasswordAsItWas()
    {
        var hook = new BeforeCommand();
        await using var cms = await StartWith(hook);
        var userId = await Flagged(cms, Roles.TenantOwner);
        var client = cms.Client();
        await SignIn(client, UserMobile, Temporary);
        var before = await User(cms, userId);
        hook.Arm(
            command => command.Contains("[AuditLogs]", StringComparison.Ordinal),
            () => throw new InvalidOperationException("The audit log cannot be written."));

        var response = await Change(client, Temporary, Chosen);

        hook.Hits.ShouldBe(1);
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        AuthCookie(response).ShouldBeNull();
        await ShouldBeUnchanged(cms, userId);
        var after = await User(cms, userId);
        after.PasswordHash.ShouldBe(before.PasswordHash);
        after.SecurityStamp.ShouldBe(before.SecurityStamp);
    }

    [GeneratedRegex("(?:<link\\b[^>]*\\bhref|<script\\b[^>]*\\bsrc)=\"(?<url>[^\"]+)\"")]
    private static partial Regex Asset();

    [GeneratedRegex("<form\\b[^>]*method=\"post\"[^>]*>.*?</form>", RegexOptions.Singleline)]
    private static partial Regex PostForm();

    [GeneratedRegex("<input\\b[^>]*>")]
    private static partial Regex InputElement();

    [GeneratedRegex("(?<name>[\\w-]+)=\"(?<value>[^\"]*)\"")]
    private static partial Regex Attribute();

    private static Task<Guid> Flagged(CmsApp cms, string role, string displayName = UserName) => cms.CreateUser(
        UserMobile,
        role,
        password: Temporary,
        mustChangePassword: true,
        displayName: displayName);

    private Task<CmsApp> StartWith(BeforeCommand hook) => CmsApp.StartAsync(sql, services: services =>
        services.ConfigureDbContext<OrakDbContext>(options => options.AddInterceptors(hook)));

    private static async Task<HttpResponseMessage> Change(
        HttpClient client,
        string current,
        string chosen,
        string? repeat = null)
    {
        var post = await PrepareChange(client, current, chosen, repeat);
        return await post();
    }

    // Posts what the rendered form would, so that a name the page does not render cannot pass. The page is
    // fetched here and posted by the caller, so that several posts can be sent at the same moment.
    private static async Task<Func<Task<HttpResponseMessage>>> PrepareChange(
        HttpClient client,
        string current,
        string chosen,
        string? repeat = null)
    {
        var page = await client.GetStringAsync(ChangePath, Ct);
        var form = PostForm().Matches(page)
            .Select(m => m.Value)
            .Single(f => f.Contains($"name=\"{CurrentField}\"", StringComparison.Ordinal));
        var fields = InputElement().Matches(form)
            .Select(input => Attribute().Matches(input.Value).ToDictionary(
                a => a.Groups["name"].Value,
                a => WebUtility.HtmlDecode(a.Groups["value"].Value)))
            .ToDictionary(a => a["name"], a => a.GetValueOrDefault("value", string.Empty));

        fields.ShouldContainKey(CurrentField);
        fields.ShouldContainKey(NewField);
        fields.ShouldContainKey(RepeatField);
        fields[CurrentField] = current;
        fields[NewField] = chosen;
        fields[RepeatField] = repeat ?? chosen;
        return () => client.PostAsync(ChangePath, new FormUrlEncodedContent(fields), Ct);
    }

    // For a session that is not shown the form: the same names, with a token from another page.
    private static FormUrlEncodedContent HandMade(string token, string current, string chosen) =>
        new(new Dictionary<string, string>
        {
            ["_handler"] = "change-password",
            ["__RequestVerificationToken"] = token,
            [CurrentField] = current,
            [NewField] = chosen,
            [RepeatField] = chosen,
        });

    private static async Task ShouldHaveChangedTo(CmsApp cms, Guid userId, string password)
    {
        var user = await User(cms, userId);
        user.MustChangePassword.ShouldBeFalse();
        (await cms.Query(db => db.Set<AuditLog>().CountAsync(a => a.Action == "User.PasswordChanged", Ct)))
            .ShouldBe(1);
        (await SignIn(cms.Client(), UserMobile, password)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    private static async Task<string> Html(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Ct));

    // The page again, with the reason and without any password, and no new session.
    private static async Task ShouldBeRejected(
        HttpResponseMessage response,
        string message,
        params string[] passwords)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AuthCookie(response).ShouldBeNull();
        var html = await Html(response);
        html.ShouldContain(message);
        foreach (var password in passwords.Where(p => p is not ("" or UserMobile or UserName)))
        {
            html.ShouldNotContain(password);
        }
    }

    private static Task<ApplicationUser> User(CmsApp cms, Guid userId) => cms.Query(db => db.Set<ApplicationUser>()
        .AsNoTracking()
        .SingleAsync(u => u.Id == userId, Ct));

    private static async Task ShouldBeUnchanged(CmsApp cms, Guid userId)
    {
        var user = await User(cms, userId);
        user.MustChangePassword.ShouldBeTrue();
        await cms.InScope(provider =>
        {
            var hasher = provider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
            hasher.VerifyHashedPassword(user, user.PasswordHash!, Temporary)
                .ShouldNotBe(PasswordVerificationResult.Failed);
            return Task.CompletedTask;
        });
        (await cms.Query(db => db.Set<AuditLog>().CountAsync(a => a.Action == "User.PasswordChanged", Ct)))
            .ShouldBe(0);
    }
}
