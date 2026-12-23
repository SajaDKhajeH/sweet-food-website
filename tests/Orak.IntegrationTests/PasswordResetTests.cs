using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Forms.Sms;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Cms;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-IDN-09")]
public sealed class PasswordResetTests(SqlServerFixture sql)
{
    private const string Path = "/account/forgot-password";
    private const string UserMobile = "09121110051";
    private const string Unknown = "09121110052";
    private const string NewPassword = "gkvwzrtnpl";
    private const string CodeInvalid = "کد نادرست است یا مهلت آن تمام شده است.";
    private const string TooOften = "تعداد درخواست‌ها زیاد بود.";
    private const string Over = "مهلت این درخواست تمام شده است.";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reset_ThroughThePages_ChangesThePasswordAndEndsOtherSessions()
    {
        var logPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{Guid.NewGuid():N}-.log");
        string code;
        await using (var cms = await CmsApp.StartAsync(sql, logPath))
        {
            var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner, mustChangePassword: true);
            await cms.UpdateUser(userId, u => u.LockoutEnd, cms.Clock.GetUtcNow().AddMinutes(10));
            await cms.UpdateUser(userId, u => u.LockoutEnd, null);
            var session = cms.Client();
            (await SignIn(session, UserMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
            await cms.UpdateUser(userId, u => u.LockoutEnd, cms.Clock.GetUtcNow().AddMinutes(10));

            var client = cms.Client();
            (await client.GetStringAsync(LoginPath, Ct)).ShouldContain($"href=\"{Path}\"");
            var page = await client.GetStringAsync(Path, Ct);
            page = await PageForm.Post(client, Path, page, "reset-mobile", ("MobileForm.Mobile", "+98 912 111 0051"));
            page.ShouldContain("data-countdown=\"120\"");
            page.ShouldContain("autocomplete=\"one-time-code\"");
            code = await Code(cms, 1);

            page = await PageForm.Post(client, Path, page, "reset-code", ("CodeForm.Code", Wrong(code)));
            page.ShouldContain(CodeInvalid);
            page = await PageForm.Post(client, Path, page, "reset-code", ("CodeForm.Code", Persian(code)));
            page = await PageForm.Post(
                client, Path, page, "reset-password", ("PasswordForm.New", NewPassword), ("PasswordForm.Repeat", "other"));
            page.ShouldContain("یکسان نیستند");
            page.ShouldNotContain(NewPassword);
            page = await PageForm.Post(
                client, Path, page, "reset-password", ("PasswordForm.New", "short"), ("PasswordForm.Repeat", "short"));
            page.ShouldContain("دست‌کم ۱۰ نویسه باشد");
            page = await PageForm.Post(
                client, Path, page, "reset-password", ("PasswordForm.New", NewPassword), ("PasswordForm.Repeat", NewPassword));
            page.ShouldContain("گذرواژه شما عوض شد");

            // Signed in directly: no longer locked, and no longer a temporary password.
            Target(await SignIn(cms.Client(), UserMobile, NewPassword)).ShouldBe("/");
            (await SignIn(cms.Client(), UserMobile)).StatusCode.ShouldBe(HttpStatusCode.OK);
            cms.Clock.Advance(cms.SecurityStampInterval + TimeSpan.FromSeconds(1));
            Target(await session.GetAsync("/", Ct)).ShouldStartWith(LoginPath);

            var entry = await cms.AuditEntry("User.PasswordRecovered");
            entry.EntityId.ShouldBe(userId);
            entry.TenantId.ShouldBe(await cms.TenantOf(userId));
            entry.ActorUserId.ShouldBeNull();
            entry.DetailsJson.ShouldBe("{}");
            (await cms.Query(db => db.Set<OutboxMessage>().IgnoreQueryFilters().CountAsync(Ct))).ShouldBe(0);
        }

        var logs = string.Concat(Directory.GetFiles(System.IO.Path.GetTempPath(), System.IO.Path.GetFileNameWithoutExtension(logPath) + "*")
            .Select(File.ReadAllText));
        logs.ShouldContain("orak-reset-code");

        // As a number of its own: the same six digits turn up by chance inside a request id or a fraction of a second.
        logs.ShouldNotMatch($"(?<![0-9a-fA-F.]){code}(?![0-9a-fA-F])");
        logs.ShouldNotContain(UserMobile);
    }

    [Fact]
    public async Task Start_NumberWithoutAnAccount_AnswersTheSameAndSendsNothing()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await cms.CreateUser(UserMobile, Roles.TenantEditor);
        await cms.CreateUser("09121110053", Roles.TenantEditor, isActive: false);
        await cms.CreateUser("09121110054", Roles.TenantOwner, tenantStatus: TenantStatus.Suspended);
        await cms.CreateUser("09121110055", Roles.TenantOwner, tenantStatus: TenantStatus.Archived);

        var pages = new List<string>();
        foreach (var mobile in new[] { Unknown, "09121110053", "09121110054", "09121110055", LoginForm.Mobile, UserMobile })
        {
            var client = cms.Client();
            var page = await PageForm.Post(
                client, Path, await client.GetStringAsync(Path, Ct), "reset-mobile", ("MobileForm.Mobile", mobile));
            page = System.Text.RegularExpressions.Regex.Replace(page, "value=\"[^\"]{40,}\"", "value");
            pages.Add(WithoutPerRequestValues(page));
        }

        // The SuperAdmin of the app is among them: their password is only reset on the server.
        pages.Distinct().ShouldHaveSingleItem();
        await Code(cms, 1);
        Sent(cms).ShouldHaveSingleItem().To.ShouldBe(UserMobile);
    }

    [Fact]
    public async Task EnterCode_NoAccount_AlwaysFails()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await With(cms, reset =>
        {
            var id = reset.Start(Unknown).Value;
            for (var i = 0; i < 7; i++)
            {
                Failure(reset.EnterCode(id, "123456")).ShouldBe("identity.reset.code_invalid");
            }

            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task EnterCode_ExpiresAfterTwoMinutes_AndAfterFiveAttempts()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        await With(cms, async reset =>
        {
            var id = reset.Start(UserMobile).Value;
            var code = await Code(cms, 1);
            cms.Clock.Advance(TimeSpan.FromMinutes(2));
            reset.CodeTimeLeft(id).ShouldBe(TimeSpan.Zero);
            Failure(reset.EnterCode(id, code)).ShouldBe("identity.reset.code_invalid");

            reset.Resend(id).IsSuccess.ShouldBeTrue();
            var second = await Code(cms, 2);
            foreach (var wrong in new[] { null, string.Empty, Wrong(second), new string('1', 100), "abc" })
            {
                Failure(reset.EnterCode(id, wrong)).ShouldBe("identity.reset.code_invalid");
            }

            Failure(reset.EnterCode(id, second)).ShouldBe("identity.reset.code_invalid");

            // The fifth attempt still counts, just before the end.
            reset.Resend(id).IsSuccess.ShouldBeTrue();
            var third = await Code(cms, 3);
            for (var i = 0; i < 4; i++)
            {
                reset.EnterCode(id, Wrong(third)).IsSuccess.ShouldBeFalse();
            }

            cms.Clock.Advance(TimeSpan.FromSeconds(119));
            reset.EnterCode(id, third).IsSuccess.ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Resend_MakesTheEarlierCodeWorthless()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        await With(cms, async reset =>
        {
            var id = reset.Start(UserMobile).Value;
            var first = await Code(cms, 1);
            reset.Resend(id).IsSuccess.ShouldBeTrue();
            var second = await Code(cms, 2);

            // One in a million is the same.
            if (first != second)
            {
                reset.EnterCode(id, first).IsSuccess.ShouldBeFalse();
            }

            reset.EnterCode(id, second).IsSuccess.ShouldBeTrue();
        });
    }

    [Theory]
    [InlineData(UserMobile)]
    [InlineData(Unknown)]
    public async Task Start_FourthCodeForANumber_IsRefusedForAQuarterOfAnHour(string mobile)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        await With(cms, reset =>
        {
            var id = reset.Start(mobile).Value;
            reset.Resend(id).IsSuccess.ShouldBeTrue();
            reset.Start(mobile).IsSuccess.ShouldBeTrue();

            Failure(reset.Start($"+98{mobile[1..]}")).ShouldBe("identity.reset.too_often");
            Failure(reset.Resend(id)).ShouldBe("identity.reset.too_often");
            reset.Start("09121110059").IsSuccess.ShouldBeTrue();

            cms.Clock.Advance(TimeSpan.FromMinutes(15));
            reset.Start(mobile).IsSuccess.ShouldBeTrue();
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task Start_EleventhCodeForANumberInADay_IsRefused()
    {
        await using var cms = await CmsApp.StartAsync(sql, configure: b => b.UseSetting("RateLimits:OtpPerHourPerIp", "1000"));
        await With(cms, reset =>
        {
            for (var i = 0; i < 10; i++)
            {
                reset.Start("09121110060").IsSuccess.ShouldBeTrue();
                cms.Clock.Advance(TimeSpan.FromMinutes(15));
            }

            Failure(reset.Start("09121110060")).ShouldBe("identity.reset.too_often");
            reset.Start("09121110061").IsSuccess.ShouldBeTrue();
            cms.Clock.Advance(TimeSpan.FromDays(1));
            reset.Start("09121110060").IsSuccess.ShouldBeTrue();
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task Start_EleventhCodeFromAnAddress_IsRefusedForAnHour()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var client = cms.Client();
        var form = await client.GetStringAsync(Path, Ct);
        Task<string> Ask(int i) => PageForm.Post(client, Path, form, "reset-mobile", ("MobileForm.Mobile", $"093500000{i:00}"));
        for (var i = 0; i < 10; i++)
        {
            (await Ask(i)).ShouldNotContain(TooOften);
        }

        (await Ask(10)).ShouldContain(TooOften);
        cms.Clock.Advance(TimeSpan.FromMinutes(59));
        (await Ask(11)).ShouldContain(TooOften);
        cms.Clock.Advance(TimeSpan.FromMinutes(1));
        (await Ask(12)).ShouldNotContain(TooOften);
    }

    [Fact]
    public async Task SetPassword_WithoutARightCode_OrTooLate_IsRefused()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var userId = await cms.CreateUser(UserMobile, Roles.TenantOwner);
        await With(cms, async reset =>
        {
            Failure(await reset.SetPasswordAsync(null, NewPassword, Ct)).ShouldBe("identity.reset.over");
            Failure(await reset.SetPasswordAsync("made-up", NewPassword, Ct)).ShouldBe("identity.reset.over");
            var id = reset.Start(UserMobile).Value;
            var code = await Code(cms, 1);
            Failure(await reset.SetPasswordAsync(id, NewPassword, Ct)).ShouldBe("identity.reset.over");

            reset.EnterCode(id, code).IsSuccess.ShouldBeTrue();
            Failure(await reset.SetPasswordAsync(id, new string('x', 129), Ct)).ShouldBe("identity.password.too_long");
            cms.Clock.Advance(TimeSpan.FromMinutes(10));
            Failure(await reset.SetPasswordAsync(id, NewPassword, Ct)).ShouldBe("identity.reset.over");
        });
        (await SignIn(cms.Client(), UserMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        // Whatever happened to the account since the code was sent wins.
        await Refused(() => cms.ChangeSecurityStamp(userId));
        await Refused(() => cms.UpdateUser(userId, u => u.IsActive, false));
        await cms.UpdateUser(userId, u => u.IsActive, true);
        cms.Clock.Advance(TimeSpan.FromMinutes(15));
        await Refused(async () => await cms.SetTenantStatus(await cms.TenantOf(userId), TenantStatus.Suspended));

        async Task Refused(Func<Task> change)
        {
            var id = string.Empty;
            await With(cms, async reset =>
            {
                var before = Sent(cms).Count;
                id = reset.Start(UserMobile).Value;
                reset.EnterCode(id, await Code(cms, before + 1)).IsSuccess.ShouldBeTrue();
            });
            await change();
            await With(cms, async reset =>
                Failure(await reset.SetPasswordAsync(id, NewPassword, Ct)).ShouldBe("identity.reset.over"));
        }
    }

    [Fact]
    public async Task SetPassword_SameFormTwice_ChangesThePasswordOnce()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        await With(cms, async reset =>
        {
            var id = reset.Start(UserMobile).Value;
            var code = await Code(cms, 1);
            reset.EnterCode(id, code).IsSuccess.ShouldBeTrue();
            reset.EnterCode(id, code).IsSuccess.ShouldBeTrue();

            var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(async i =>
            {
                Result? result = null;
                await With(cms, async other => result = await other.SetPasswordAsync(id, $"{NewPassword}{i}", Ct));
                return result!.IsSuccess;
            }));

            results.Count(r => r).ShouldBe(1);
        });
        await cms.AuditEntry("User.PasswordRecovered");
    }

    [Fact]
    public async Task Start_ProviderFails_AnswersAsUsual()
    {
        await using var cms = await CmsApp.StartAsync(sql, services: s => s.AddSingleton<ISmsSender, BrokenSender>());
        await cms.CreateUser(UserMobile, Roles.TenantOwner);
        var client = cms.Client();

        var page = await PageForm.Post(
            client, Path, await client.GetStringAsync(Path, Ct), "reset-mobile", ("MobileForm.Mobile", UserMobile));

        page.ShouldContain("اگر این شماره ثبت شده باشد");
        page = await PageForm.Post(client, Path, page, "reset-code", ("CodeForm.Code", "1"));
        page.ShouldContain(CodeInvalid);
        cms.Clock.Advance(TimeSpan.FromMinutes(15));
        (await PageForm.Post(client, Path, page, "reset-code", ("CodeForm.Code", "1"))).ShouldContain(Over);
    }

    [Fact]
    public async Task Page_TooManyRequests_IsRefusedApartFromTheLoginPage()
    {
        await using var cms = await CmsApp.StartAsync(sql, loginLimit: 2);
        var client = cms.Client();
        await client.GetAsync(Path, Ct);
        await client.GetAsync(Path, Ct);

        (await client.GetAsync(Path, Ct)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await client.GetAsync(LoginPath, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public void FakeFile_InProduction_PreventsTheStart()
    {
        using var app = WebHosts.Host<CmsHost>(
            sql.ConnectionString("none"), "Production", builder => builder.UseSetting("Sms:FakeFile", "sms.txt"));

        Should.Throw<OptionsValidationException>(() => app.CreateClient()).Message.ShouldContain("Sms:FakeFile");
    }

    private static string? Failure(Result result) => result.Error?.Code;

    private static string Wrong(string code) => code[..^1] + (char)('0' + ((code[^1] - '0' + 1) % 10));

    private static string Persian(string code) => " " + string.Concat(code.Select(c => (char)(c - '0' + '۰')));

    private static List<SmsMessage> Sent(CmsApp cms)
    {
        List<SmsMessage> sent = [];
        cms.InScope(services =>
        {
            sent = [.. services.GetRequiredService<FakeSmsSender>().Sent];
            return Task.CompletedTask;
        }).GetAwaiter().GetResult();
        return sent;
    }

    // Sent apart from the request, so it can arrive a moment later.
    private static async Task<string> Code(CmsApp cms, int count)
    {
        for (var i = 0; i < 200 && Sent(cms).Count < count; i++)
        {
            await Task.Delay(50, Ct);
        }

        var message = Sent(cms)[count - 1];
        message.Template.ShouldBe("orak-reset-code");
        message.Code.ShouldMatch("^[0-9]{6}$");
        return message.Code;
    }

    private static Task With(CmsApp cms, Func<PasswordResetService, Task> action) =>
        cms.InScope(services => action(services.GetRequiredService<PasswordResetService>()));

    private sealed class BrokenSender : ISmsSender
    {
        public Task<Result> SendAsync(SmsMessage message, CancellationToken ct) => throw new InvalidOperationException("Broken");
    }
}
