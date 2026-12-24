using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

/// <summary>The editors of an owner, with the session of a real sign-in and the scope of a circuit; and one's own account.</summary>
public sealed class TenantUserTests(SqlServerFixture sql)
{
    private const string OwnerMobile = "09121110061";
    private const string EditorMobile = "09121110062";
    private const string OtherMobile = "09121110063";
    private const string NewPassword = "gkvwzrtnpl";
    private const string AccountPath = "/account";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Feature", "F-IDN-07")]
    public async Task Create_EditorSignsInWithTheOneTimePassword_AndHasToChangeIt()
    {
        var (cms, probe, _) = await Ready();
        await using var _1 = cms;
        var password = string.Empty;
        await As(cms, probe, OwnerMobile, async service =>
        {
            (await service.CreateEditorAsync(" ", EditorMobile, Ct)).Error?.Code.ShouldBe("identity.user.name_required");
            (await service.CreateEditorAsync("Reza", "12", Ct)).Error?.Code.ShouldBe("identity.user.mobile_invalid");
            (await service.CreateEditorAsync("Reza", Mobile, Ct)).Error?.Code.ShouldBe("identity.user.mobile_taken");
            password = (await service.CreateEditorAsync(" Reza ", "+98 912 111 0062", Ct)).Value;

            var list = (await service.ListAsync(Ct)).Value;
            list.Select(u => (u.Name, u.Mobile, u.IsOwner, u.IsActive, u.HasTemporaryPassword)).ShouldBe(
                [("Sara", OwnerMobile, true, true, false), ("Reza", EditorMobile, false, true, true)]);
        });

        var editor = cms.Client();
        await SignIn(editor, EditorMobile, password);
        Target(await editor.GetAsync("/", Ct)).ShouldBe("/account/change-password");
        var entry = await cms.Query(db => db.Set<AuditLog>().AsNoTracking()
            .SingleAsync(a => a.Action == "User.Created" && a.DetailsJson == """{"role":"TenantEditor"}""", Ct));
        entry.TenantId.ShouldNotBeNull();
        entry.ActorUserId.ShouldNotBeNull();
    }

    [Fact]
    [Trait("Feature", "F-IDN-07")]
    public async Task Deactivate_EndsTheSessionAndTheLogin_ActivateUndoesIt()
    {
        var (cms, probe, tenantId) = await Ready();
        await using var _ = cms;
        var editorId = await cms.CreateUser(EditorMobile, Roles.TenantEditor, tenantId: tenantId);
        var session = cms.Client();
        await SignIn(session, EditorMobile);
        (await session.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await As(cms, probe, OwnerMobile, async service =>
        {
            (await service.DeactivateAsync(editorId, Ct)).IsSuccess.ShouldBeTrue();
            (await service.DeactivateAsync(editorId, Ct)).IsSuccess.ShouldBeTrue();
        });

        (await SignIn(cms.Client(), EditorMobile)).StatusCode.ShouldBe(HttpStatusCode.OK);
        cms.Clock.Advance(cms.SecurityStampInterval + TimeSpan.FromSeconds(1));
        Target(await session.GetAsync("/", Ct)).ShouldStartWith(LoginPath);

        await As(cms, probe, OwnerMobile, async service => (await service.ActivateAsync(editorId, Ct)).IsSuccess.ShouldBeTrue());

        (await SignIn(cms.Client(), EditorMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        // Once each: the repeated one changed nothing.
        (await cms.AuditEntry("User.Deactivated")).EntityId.ShouldBe(editorId);
        (await cms.AuditEntry("User.Activated")).TenantId.ShouldBe(tenantId);
    }

    [Fact]
    [Trait("Feature", "F-IDN-07")]
    public async Task ResetPassword_ReplacesItWithATemporaryOne()
    {
        var (cms, probe, tenantId) = await Ready();
        await using var _ = cms;
        var editorId = await cms.CreateUser(EditorMobile, Roles.TenantEditor, tenantId: tenantId);
        await cms.UpdateUser(editorId, u => u.LockoutEnd, cms.Clock.GetUtcNow().AddMinutes(10));
        var password = string.Empty;

        await As(cms, probe, OwnerMobile, async service => password = (await service.ResetPasswordAsync(editorId, Ct)).Value);

        (await SignIn(cms.Client(), EditorMobile)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var editor = cms.Client();
        await SignIn(editor, EditorMobile, password);
        Target(await editor.GetAsync("/", Ct)).ShouldBe("/account/change-password");
        var entry = await cms.AuditEntry("User.PasswordReset");
        entry.EntityId.ShouldBe(editorId);
        entry.DetailsJson.ShouldBe("{}");
    }

    // The owner is refused as a target, so the last one cannot be lost; another tenant's user does not exist.
    [Fact]
    [Trait("Feature", "F-IDN-07")]
    public async Task Changes_OfAnOwnerOrAForeignUser_AreRefused()
    {
        var (cms, probe, tenantId) = await Ready();
        await using var _ = cms;
        var foreign = await cms.CreateUser(OtherMobile, Roles.TenantEditor);
        await As(cms, probe, OwnerMobile, async service =>
        {
            var owner = (await service.ListAsync(Ct)).Value.ShouldHaveSingleItem();
            foreach (var (id, code) in new[]
            {
                (owner.Id, "identity.user.owner_protected"),
                (foreign, "identity.user.staff_not_found"),
                (cms.SuperAdminId, "identity.user.staff_not_found"),
                (Guid.NewGuid(), "identity.user.staff_not_found"),
            })
            {
                (await service.DeactivateAsync(id, Ct)).Error?.Code.ShouldBe(code);
                (await service.ActivateAsync(id, Ct)).Error?.Code.ShouldBe(code);
                (await service.ResetPasswordAsync(id, Ct)).Error?.Code.ShouldBe(code);
            }
        });

        foreach (var mobile in new[] { OwnerMobile, OtherMobile, Mobile })
        {
            (await SignIn(cms.Client(), mobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        }

        tenantId.ShouldNotBe(await cms.TenantOf(foreign));
    }

    [Theory]
    [Trait("Feature", "F-IDN-07")]
    [InlineData(Roles.TenantEditor)]
    [InlineData(Roles.SuperAdmin)]
    public async Task Everything_ForAnyoneButTheOwner_IsRefused(string role)
    {
        var (cms, probe, tenantId) = await Ready();
        await using var _ = cms;
        var id = await cms.CreateUser(EditorMobile, role, tenantId: role == Roles.SuperAdmin ? null : tenantId);
        await As(cms, probe, EditorMobile, async service =>
        {
            const string Denied = "identity.access.denied";
            (await service.ListAsync(Ct)).Error?.Code.ShouldBe(Denied);
            (await service.CreateEditorAsync("Ali", OtherMobile, Ct)).Error?.Code.ShouldBe(Denied);
            (await service.DeactivateAsync(id, Ct)).Error?.Code.ShouldBe(Denied);
            (await service.ActivateAsync(id, Ct)).Error?.Code.ShouldBe(Denied);
            (await service.ResetPasswordAsync(id, Ct)).Error?.Code.ShouldBe(Denied);
        });

        var client = cms.Client();
        await SignIn(client, EditorMobile);
        (await client.GetAsync("/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync("/users/new", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-IDN-07")]
    public async Task MaxUsers_CountsActiveUsers_AlsoWhenTwoAreAddedAtOnce()
    {
        var (cms, probe, tenantId) = await Ready(maxUsers: 3);
        await using var _ = cms;
        var inactive = await cms.CreateUser(OtherMobile, Roles.TenantEditor, isActive: false, tenantId: tenantId);
        await As(cms, probe, OwnerMobile, async service =>
            (await service.CreateEditorAsync("One", EditorMobile, Ct)).IsSuccess.ShouldBeTrue());

        // One place is left.
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async i =>
        {
            string? code = null;
            await As(cms, probe, OwnerMobile, async service =>
                code = (await service.CreateEditorAsync("More", $"0935000001{i}", Ct)).Error?.Code);
            return code;
        }));

        results.Count(r => r is null).ShouldBe(1);
        results.Where(r => r is not null).ShouldAllBe(r => r == "identity.user.limit_reached");
        await As(cms, probe, OwnerMobile, async service =>
        {
            (await service.ActivateAsync(inactive, Ct)).Error?.Code.ShouldBe("identity.user.limit_reached");
            var editor = (await service.ListAsync(Ct)).Value.Single(u => u.Mobile == EditorMobile);
            (await service.DeactivateAsync(editor.Id, Ct)).IsSuccess.ShouldBeTrue();
            (await service.ActivateAsync(inactive, Ct)).IsSuccess.ShouldBeTrue();
        });
    }

    [Theory]
    [Trait("Feature", "F-IDN-08")]
    [InlineData(Roles.TenantEditor)]
    [InlineData(Roles.SuperAdmin)]
    public async Task Account_ChangesNameAndPassword_AndKeepsOnlyThisSession(string role)
    {
        await using var cms = await CmsApp.StartAsync(sql);
        var id = await cms.CreateUser(EditorMobile, role, displayName: "Reza");
        var client = cms.Client();
        var other = cms.Client();
        await SignIn(client, EditorMobile);
        await SignIn(other, EditorMobile);

        var page = await client.GetStringAsync(AccountPath, Ct);
        page.ShouldContain("value=\"Reza\"");
        page = await PageForm.Post(client, AccountPath, page, "account-name", ("NameForm.Name", " "));
        page.ShouldContain("وارد کردن نام الزامی است.");
        page = await PageForm.Post(client, AccountPath, page, "account-name", ("NameForm.Name", " Reza Karimi "));
        page.ShouldContain("نام شما ذخیره شد.");

        page = await Change(page, "wrong-password", NewPassword, NewPassword);
        page.ShouldContain("گذرواژه فعلی نادرست است.");
        page = await Change(page, Password, NewPassword, "different-one");
        page.ShouldContain("یکسان نیستند");
        page = await Change(page, Password, Password, Password);
        page.ShouldContain("با گذرواژه فعلی متفاوت باشد");
        page = await Change(page, Password, "short", "short");
        page.ShouldContain("دست‌کم ۱۰ حرف باشد");
        page = await Change(page, Password, NewPassword, NewPassword);
        page.ShouldContain("گذرواژه شما عوض شد.");
        page.ShouldNotContain(NewPassword);

        cms.Clock.Advance(cms.SecurityStampInterval + TimeSpan.FromSeconds(1));
        (await client.GetStringAsync(AccountPath, Ct)).ShouldContain("value=\"Reza Karimi\"");
        Target(await other.GetAsync(AccountPath, Ct)).ShouldStartWith(LoginPath);
        (await SignIn(cms.Client(), EditorMobile, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var renamed = await cms.AuditEntry("User.Renamed");
        renamed.EntityId.ShouldBe(id);
        renamed.ActorUserId.ShouldBe(id);
        renamed.DetailsJson.ShouldBe("{}");
        (await cms.AuditEntry("User.PasswordChanged")).ActorUserId.ShouldBe(id);

        Task<string> Change(string html, string current, string chosen, string repeat) => PageForm.Post(
            client,
            AccountPath,
            html,
            "account-password",
            ("PasswordForm.Current", current),
            ("PasswordForm.New", chosen),
            ("PasswordForm.Repeat", repeat));
    }

    [Fact]
    [Trait("Feature", "F-IDN-08")]
    public async Task Account_WithoutASession_OrWithATemporaryPassword_IsClosed()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await cms.CreateUser(EditorMobile, Roles.TenantEditor, mustChangePassword: true);
        Target(await cms.Client().GetAsync(AccountPath, Ct)).ShouldStartWith(LoginPath);
        var client = cms.Client();
        await SignIn(client, EditorMobile);

        Target(await client.GetAsync(AccountPath, Ct)).ShouldBe("/account/change-password");
    }

    // A provisioned tenant, because the limit comes from its plan. Its owner has chosen a password.
    private async Task<(CmsApp Cms, SessionProbe Probe, Guid TenantId)> Ready(int maxUsers = 20)
    {
        var probe = new SessionProbe();
        var cms = await CmsApp.StartAsync(sql, services: services => services.AddSingleton<IStartupFilter>(probe));
        var tenantId = Guid.Empty;
        await cms.InScope(async services =>
        {
            using var platform = services.GetRequiredService<IPlatformOperationScope>().Begin();
            var db = services.GetRequiredService<OrakDbContext>();
            var plan = await db.Set<Plan>().SingleAsync(Ct);
            db.Entry(plan).Property(p => p.LimitsJson).CurrentValue =
                plan.LimitsJson.Replace("\"maxUsers\":20", $"\"maxUsers\":{maxUsers}", StringComparison.Ordinal);
            plan.LimitsJson.ShouldContain($"\"maxUsers\":{maxUsers}");

            var tenant = Tenant.Create("Parche", "parche", Vertical.FabricShop).Value;
            tenant.Activate(cms.Clock.GetUtcNow());
            var now = cms.Clock.GetUtcNow();
            db.Add(tenant);
            db.Add(Subscription.StartTrial(tenant.Id, plan.Id, now, now.AddDays(14), now, now.AddDays(14)));
            await db.SaveChangesAsync(Ct);
            tenantId = tenant.Id;
        });
        await cms.CreateUser(OwnerMobile, Roles.TenantOwner, displayName: "Sara", tenantId: tenantId);
        return (cms, probe, tenantId);
    }

    // The scope of a circuit that this user has opened.
    private static async Task As(CmsApp cms, SessionProbe probe, string mobile, Func<TenantUserService, Task> action)
    {
        var client = cms.Client();
        (await SignIn(client, mobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        await client.GetAsync(LoginPath, Ct);
        var principal = probe.User;
        await cms.InScope(async services =>
        {
            (await services.GetRequiredService<CircuitSession>().StartAsync(principal, Ct)).ShouldBeTrue();
            await action(services.GetRequiredService<TenantUserService>());
        });
    }
}
