using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-IDN-03")]
public sealed class LoginLockoutTests(SqlServerFixture sql)
{
    private const string WrongPassword = "wrong-password";
    private const string InvalidMessage = "شماره موبایل یا گذرواژه نادرست است.";
    private const string WrongPasswordDetails = """{"reason":"wrong_password"}""";
    private const string LockedOutDetails = """{"reason":"locked_out"}""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_AfterFourFailures_RightPasswordSignsIn()
    {
        await using var cms = await CmsApp.StartAsync(sql);

        await Fail(cms, 4);
        var response = await SignIn(cms.Client());

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AuthCookie(response).ShouldNotBeNull();
    }

    [Fact]
    public async Task Login_AfterFiveFailures_RightPasswordFailsLikeAnyOtherAttempt()
    {
        var logs = Directory.CreateTempSubdirectory("orak-test-").FullName;
        Guid userId;

        await using (var cms = await CmsApp.StartAsync(sql, Path.Combine(logs, "log-.json")))
        {
            userId = cms.SuperAdminId;
            var before = DateTimeOffset.UtcNow;
            await Fail(cms, 5);

            // Identity reads the system clock for the lock, not the application's TimeProvider.
            var lockoutEnd = (await User(cms, userId)).LockoutEnd.ShouldNotBeNull();
            lockoutEnd.ShouldBeInRange(before.AddMinutes(15), DateTimeOffset.UtcNow.AddMinutes(15));

            var locked = await SignIn(cms.Client());
            var unknown = await SignIn(cms.Client(), "09129999999");

            locked.StatusCode.ShouldBe(HttpStatusCode.OK);
            AuthCookie(locked).ShouldBeNull();
            var html = await locked.Content.ReadAsStringAsync(Ct);
            html.ShouldContain(InvalidMessage);
            WithoutPerRequestValues(html)
                .ShouldBe(WithoutPerRequestValues(await unknown.Content.ReadAsStringAsync(Ct)));

            var own = (await cms.LoginEntries()).Where(a => a.EntityId == userId).ToList();
            own.Count.ShouldBe(6);
            own.ShouldAllBe(a => a.Action == "User.LoginFailed");
            own.Count(a => a.DetailsJson == WrongPasswordDetails).ShouldBe(5);
            own.Count(a => a.DetailsJson == LockedOutDetails).ShouldBe(1);
        }

        var lines = (await ReadLog(logs)).Split('\n');
        var line = lines.Where(l => l.Contains("Account locked", StringComparison.Ordinal)).ShouldHaveSingleItem();
        line.ShouldContain("\"@l\":\"Warning\"");
        line.ShouldContain($"\"UserId\":\"{userId}\"");
        line.ShouldNotContain(Mobile);
    }

    [Fact]
    public async Task Login_WhileLocked_CostsOneHashAndDoesNotExtendTheLock()
    {
        var hasher = new CountingHasher();
        await using var cms = await CmsApp.StartAsync(sql, services: services =>
            services.AddSingleton<IPasswordHasher<ApplicationUser>>(hasher));
        await Fail(cms, 5);
        var lockoutEnd = (await User(cms, cms.SuperAdminId)).LockoutEnd;

        foreach (var password in new[] { WrongPassword, Password })
        {
            hasher.Calls = 0;

            await SignIn(cms.Client(), password: password);

            hasher.Calls.ShouldBe(1);
        }

        var user = await User(cms, cms.SuperAdminId);
        user.LockoutEnd.ShouldBe(lockoutEnd);
        user.AccessFailedCount.ShouldBe(0);
    }

    [Fact]
    public async Task Login_WhileAnotherAccountIsLocked_RightPasswordSignsIn()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var editor = await cms.CreateUser("09120000001", Roles.TenantEditor);

        await Fail(cms, 5);
        var response = await SignIn(cms.Client(), "09120000001");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await User(cms, editor)).LockoutEnd.ShouldBeNull();
    }

    [Fact]
    public async Task Login_AfterTheLockEnded_RightPasswordSignsIn()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Fail(cms, 5);

        // The lock follows the system clock, so it is ended in the database rather than by advancing time.
        await cms.Query(db => db.Set<ApplicationUser>()
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddSeconds(-1)), Ct));
        var response = await SignIn(cms.Client());

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Login_Success_StartsTheCountAgain()
    {
        await using var cms = await CmsApp.StartAsync(sql);

        for (var round = 0; round < 2; round++)
        {
            await Fail(cms, 4);
            (await User(cms, cms.SuperAdminId)).AccessFailedCount.ShouldBe(4);

            (await SignIn(cms.Client())).StatusCode.ShouldBe(HttpStatusCode.Redirect);

            var user = await User(cms, cms.SuperAdminId);
            user.AccessFailedCount.ShouldBe(0);
            user.LockoutEnd.ShouldBeNull();
        }
    }

    [Fact]
    public async Task Accounts_CreatedByUserManager_CanBeLockedOut()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var editor = await cms.CreateUser("09120000001", Roles.TenantEditor);

        (await User(cms, cms.SuperAdminId)).LockoutEnabled.ShouldBeTrue();
        (await User(cms, editor)).LockoutEnabled.ShouldBeTrue();
    }

    // Guesses sent together must count like guesses sent one after another.
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(12)]
    public async Task Login_ParallelWrongPasswords_AreAllCounted(int attempts)
    {
        var logs = Directory.CreateTempSubdirectory("orak-test-").FullName;

        await using (var cms = await CmsApp.StartAsync(sql, Path.Combine(logs, "log-.json")))
        {
            var posts = new List<Func<Task<HttpResponseMessage>>>();
            for (var i = 0; i < attempts; i++)
            {
                posts.Add(await PrepareSignIn(cms.Client(), password: WrongPassword));
            }

            var responses = await Task.WhenAll(posts.Select(post => Task.Run(post, Ct)));

            foreach (var response in responses)
            {
                response.StatusCode.ShouldBe(HttpStatusCode.OK);
                AuthCookie(response).ShouldBeNull();
                (await response.Content.ReadAsStringAsync(Ct)).ShouldContain(InvalidMessage);
            }

            var entries = await cms.LoginEntries();
            entries.Count.ShouldBe(attempts);
            var verified = entries.Count(a => a.DetailsJson == WrongPasswordDetails);
            verified.ShouldBeGreaterThanOrEqualTo(Math.Min(attempts, 5));
            entries.Count(a => a.DetailsJson == LockedOutDetails).ShouldBe(attempts - verified);

            var user = await User(cms, cms.SuperAdminId);
            if (attempts < 5)
            {
                user.AccessFailedCount.ShouldBe(attempts);
                user.LockoutEnd.ShouldBeNull();
            }
            else
            {
                user.AccessFailedCount.ShouldBe(0);
                user.LockoutEnd.ShouldNotBeNull().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(14));
            }
        }

        var log = await ReadLog(logs);
        log.ShouldContain("Login failed");
        log.ShouldNotContain("Failed login not counted");
    }

    // The right password among wrong ones, as when a user signs in while someone else is guessing. With earlier
    // failures the account may be locked before a right one is recorded, so which of those sign in depends on the
    // order of the writes. No request may fail, and a right password is never counted.
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Login_ParallelRightAndWrongPasswords_AreAllAnsweredAndAudited(int earlierFailures)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Fail(cms, earlierFailures);
        var posts = new List<Func<Task<HttpResponseMessage>>>();
        for (var i = 0; i < 8; i++)
        {
            posts.Add(await PrepareSignIn(cms.Client(), password: i % 2 == 0 ? Password : WrongPassword));
        }

        var responses = await Task.WhenAll(posts.Select(post => Task.Run(post, Ct)));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK || r.StatusCode == HttpStatusCode.Redirect);
        var entries = await cms.LoginEntries();
        entries.Count.ShouldBe(earlierFailures + 8);
        entries.Count(a => a.Action == "User.LoginSucceeded")
            .ShouldBe(responses.Count(r => r.StatusCode == HttpStatusCode.Redirect));
        entries.Count(a => a.DetailsJson == WrongPasswordDetails).ShouldBeLessThanOrEqualTo(earlierFailures + 4);

        // Four failures do not reach the limit, so without earlier ones every right password signs in.
        if (earlierFailures == 0)
        {
            responses.Count(r => r.StatusCode == HttpStatusCode.Redirect).ShouldBe(4);
        }
    }

    // A double submit, or several. Every one carries the right password, so none may be refused or counted.
    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 2)]
    [InlineData(4, 2)]
    [InlineData(2, 8)]
    [InlineData(4, 8)]
    public async Task Login_RightPasswordSentTwiceAtOnce_SignsInAndDoesNotLock(int earlierFailures, int simultaneous)
    {
        await using var cms = await CmsApp.StartAsync(sql);

        for (var round = 0; round < 5; round++)
        {
            await cms.Query(db => db.Set<ApplicationUser>()
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.AccessFailedCount, earlierFailures), Ct));
            var posts = new List<Func<Task<HttpResponseMessage>>>();
            for (var i = 0; i < simultaneous; i++)
            {
                posts.Add(await PrepareSignIn(cms.Client()));
            }

            var responses = await Task.WhenAll(posts.Select(post => Task.Run(post, Ct)));

            responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Redirect);
            responses.ShouldAllBe(r => AuthCookie(r) != null);
            var user = await User(cms, cms.SuperAdminId);
            user.AccessFailedCount.ShouldBe(0);
            user.LockoutEnd.ShouldBeNull();
        }

        var entries = await cms.LoginEntries();
        entries.Count.ShouldBe(5 * simultaneous);
        entries.ShouldAllBe(a => a.Action == "User.LoginSucceeded" && a.ActorUserId == cms.SuperAdminId);
    }

    // The reset of the count and the audit entry are one transaction: when the second fails, neither stays.
    [Fact]
    public async Task Login_AuditEntryCannotBeStored_ResetsNothingAndIssuesNoCookie()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Fail(cms, 2);
        await cms.Query(db => db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE [platform].[AuditLogs] ADD CONSTRAINT [CK_Test] CHECK ([Action] <> N'User.LoginSucceeded')",
            Ct));

        var response = await SignIn(cms.Client());

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        AuthCookie(response).ShouldBeNull();
        var user = await User(cms, cms.SuperAdminId);
        user.AccessFailedCount.ShouldBe(2);
        user.LastLoginAt.ShouldBeNull();
        (await cms.LoginEntries()).Count.ShouldBe(2);
    }

    // The account is changed immediately before the write that records the login: after every check of it.
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Login_LockedAsItIsRecorded_IsRefused(int earlierFailures)
    {
        var hook = new BeforeCommand();
        await using var cms = await StartWith(hook);
        await Fail(cms, earlierFailures);
        hook.Arm(IsLoginWrite, () => cms.InScope(async provider =>
        {
            var users = provider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByIdAsync(cms.SuperAdminId.ToString())).ShouldNotBeNull();
            for (var i = earlierFailures; i < 5; i++)
            {
                (await users.AccessFailedAsync(user)).Succeeded.ShouldBeTrue();
            }
        }));

        var response = await SignIn(cms.Client());

        hook.Hits.ShouldBe(1);
        await ShouldBeRefused(cms, response, earlierFailures, LockedOutDetails);
        var stored = await User(cms, cms.SuperAdminId);
        stored.LockoutEnd.ShouldNotBeNull().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(14));
        stored.AccessFailedCount.ShouldBe(0);
    }

    // Deactivation is written without a new concurrency stamp, so that nothing but the account's state can stop it.
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Login_DeactivatedAsItIsRecorded_IsRefused(int earlierFailures)
    {
        var hook = new BeforeCommand();
        await using var cms = await StartWith(hook);
        await Fail(cms, earlierFailures);
        hook.Arm(IsLoginWrite, () => cms.Query(db => db.Set<ApplicationUser>()
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false), Ct)));

        var response = await SignIn(cms.Client());

        hook.Hits.ShouldBe(1);
        await ShouldBeRefused(cms, response, earlierFailures, """{"reason":"inactive"}""");
        (await User(cms, cms.SuperAdminId)).AccessFailedCount.ShouldBe(earlierFailures);
    }

    // Earlier than the write: the account has passed the checks made in memory, and its roles are about to be read.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Login_ChangedAfterItsChecksBeforeItIsRecorded_IsRefused(bool locked)
    {
        var hook = new BeforeCommand();
        await using var cms = await StartWith(hook);
        await Fail(cms, 2);
        hook.Arm(
            sql => sql.Contains("[UserRoles]", StringComparison.Ordinal),
            () => cms.Query(db => db.Set<ApplicationUser>().ExecuteUpdateAsync(
                s =>
                {
                    if (locked)
                    {
                        s.SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddMinutes(15));
                    }
                    else
                    {
                        s.SetProperty(u => u.IsActive, false);
                    }
                },
                Ct)));

        var response = await SignIn(cms.Client());

        hook.Hits.ShouldBe(1);
        await ShouldBeRefused(cms, response, 2, locked ? LockedOutDetails : """{"reason":"inactive"}""");
    }

    // A right password signs in between the reading and the writing of a failure: the failure came with no
    // successful login after it that has seen it, so it is counted, from zero.
    [Fact]
    public async Task Login_SucceedsWhileAFailureIsBeingCounted_TheFailureIsStillCounted()
    {
        var hook = new BeforeCommand();
        await using var cms = await StartWith(hook);
        await Fail(cms, 2);
        var right = await PrepareSignIn(cms.Client());
        var wrong = await PrepareSignIn(cms.Client(), password: WrongPassword);
        HttpResponseMessage? signedIn = null;
        hook.Arm(
            sql => sql.Contains("UPDATE", StringComparison.Ordinal)
                && sql.Contains("[AccessFailedCount]", StringComparison.Ordinal),
            async () => signedIn = await right());

        var refused = await wrong();

        hook.Hits.ShouldBe(1);
        AuthCookie(signedIn.ShouldNotBeNull()).ShouldNotBeNull();
        refused.StatusCode.ShouldBe(HttpStatusCode.OK);
        AuthCookie(refused).ShouldBeNull();
        (await User(cms, cms.SuperAdminId)).AccessFailedCount.ShouldBe(1);
        (await cms.LoginEntries()).Count(a => a.DetailsJson == WrongPasswordDetails).ShouldBe(3);
    }

    // Another write of the account, which changes neither its lock nor its state, does not stop the login.
    [Fact]
    public async Task Login_AccountOnlyRewrittenAsItIsRecorded_SignsIn()
    {
        var hook = new BeforeCommand();
        await using var cms = await StartWith(hook);
        await Fail(cms, 2);
        hook.Arm(IsLoginWrite, () => cms.Query(db => db.Set<ApplicationUser>()
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.ConcurrencyStamp, Guid.NewGuid().ToString()), Ct)));

        var response = await SignIn(cms.Client());

        hook.Hits.ShouldBe(1);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AuthCookie(response).ShouldNotBeNull();
        var user = await User(cms, cms.SuperAdminId);
        user.AccessFailedCount.ShouldBe(0);
        user.LastLoginAt.ShouldNotBeNull();
        (await cms.LoginEntries()).Count(a => a.Action == "User.LoginSucceeded").ShouldBe(1);
    }

    // The hash is rewritten with the current cost at sign-in; losing that write to another must not fail the login.
    [Fact]
    public async Task Login_PasswordRehashLostToAnotherWrite_SignsIn()
    {
        var hook = new BeforeCommand();
        await using var cms = await StartWith(hook);
        var weak = new PasswordHasher<ApplicationUser>(
            Options.Create(new PasswordHasherOptions { IterationCount = 1000 }));
        var user = await User(cms, cms.SuperAdminId);
        var hash = weak.HashPassword(user, Password);
        await cms.Query(db => db.Set<ApplicationUser>()
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordHash, hash), Ct));
        hook.Arm(
            sql => sql.Contains("UPDATE", StringComparison.Ordinal)
                && sql.Contains("[PasswordHash]", StringComparison.Ordinal),
            () => cms.Query(db => db.Set<ApplicationUser>()
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.ConcurrencyStamp, Guid.NewGuid().ToString()), Ct)));

        var response = await SignIn(cms.Client());

        hook.Hits.ShouldBe(1);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var stored = await User(cms, cms.SuperAdminId);
        stored.PasswordHash.ShouldBe(hash);
        stored.LastLoginAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Login_WhileStrangersKeepTheAccountLocked_WorksInABrowserOfTheUser()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var own = Browser(cms, DeviceOf(await SignIn(cms.Client())));
        await Fail(cms, 5);
        var lockoutEnd = (await User(cms, cms.SuperAdminId)).LockoutEnd.ShouldNotBeNull();

        AuthCookie(await SignIn(cms.Client())).ShouldBeNull("a browser nobody knows");
        AuthCookie(await SignIn(own, password: WrongPassword)).ShouldBeNull();
        (await User(cms, cms.SuperAdminId)).LockoutEnd.ShouldBe(lockoutEnd);

        AuthCookie(await SignIn(own)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Login_InABrowserOfTheUser_HasTheSameNumberOfAttemptsWhileLocked()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var own = Browser(cms, DeviceOf(await SignIn(cms.Client())));
        await Fail(cms, 5);
        for (var i = 0; i < 5; i++)
        {
            AuthCookie(await SignIn(own, password: WrongPassword)).ShouldBeNull();
        }

        AuthCookie(await SignIn(own)).ShouldBeNull();
        (await cms.LoginEntries()).Count(a => a.DetailsJson == LockedOutDetails).ShouldBe(1);
    }

    [Fact]
    public async Task Login_WithTheBrowserOfSomebodyElseOrAForgedOne_StaysLocked()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        const string mobile = "09121112233";
        await cms.CreateUser(mobile, Roles.SuperAdmin);
        var other = Browser(cms, DeviceOf(await SignIn(cms.Client(), mobile)));
        var forged = Browser(cms, "__Host-orak.device=x");
        await Fail(cms, 5);

        AuthCookie(await SignIn(other)).ShouldBeNull();
        AuthCookie(await SignIn(forged)).ShouldBeNull();
    }

    private static string DeviceOf(HttpResponseMessage signedIn)
    {
        var cookie = signedIn.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("__Host-orak.device=", StringComparison.Ordinal));
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("secure", Case.Insensitive);
        return cookie.Split(';')[0];
    }

    /// <summary>A browser without a session, with this cookie of an earlier one.</summary>
    private static HttpClient Browser(CmsApp cms, string device)
    {
        var client = cms.Client();
        client.DefaultRequestHeaders.Add("Cookie", device);
        return client;
    }

    private Task<CmsApp> StartWith(BeforeCommand hook) => CmsApp.StartAsync(sql, services: services =>
        services.ConfigureDbContext<OrakDbContext>(options => options.AddInterceptors(hook)));

    // The statement that records a successful login.
    private static bool IsLoginWrite(string commandText) =>
        commandText.Contains("UPDATE", StringComparison.Ordinal)
        && commandText.Contains("[LastLoginAt]", StringComparison.Ordinal);

    private static async Task ShouldBeRefused(
        CmsApp cms,
        HttpResponseMessage response,
        int earlierFailures,
        string details)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AuthCookie(response).ShouldBeNull();
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain(InvalidMessage);
        var entries = await cms.LoginEntries();
        entries.Count.ShouldBe(earlierFailures + 1);
        entries.ShouldAllBe(a => a.Action == "User.LoginFailed" && a.ActorUserId == null);
        entries.Count(a => a.DetailsJson == details).ShouldBe(1);
        (await User(cms, cms.SuperAdminId)).LastLoginAt.ShouldBeNull();
    }

    // The logger may still hold the file for a moment after requests that were answered together.
    private static async Task<string> ReadLog(string directory)
    {
        await using var file = new FileStream(
            Directory.GetFiles(directory).ShouldHaveSingleItem(),
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite);
        using var reader = new StreamReader(file);
        return await reader.ReadToEndAsync(Ct);
    }

    private static async Task Fail(CmsApp cms, int times)
    {
        for (var i = 0; i < times; i++)
        {
            var response = await SignIn(cms.Client(), password: WrongPassword);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    private static Task<ApplicationUser> User(CmsApp cms, Guid id) =>
        cms.Query(db => db.Set<ApplicationUser>().AsNoTracking().SingleAsync(u => u.Id == id, Ct));
}
