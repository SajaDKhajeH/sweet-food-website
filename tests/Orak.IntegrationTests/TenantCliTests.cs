using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Domain;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;
using Orak.Web.Cms.Cli;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

/// <summary>The life of a tenant as an operator runs it, from the command line to the browser.</summary>
[Trait("Feature", "F-PLT-03")]
[Trait("Feature", "F-PLT-09")]
public sealed partial class TenantCliTests(SqlServerFixture sql)
{
    private const string OwnerMobile = "09121110031";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string[] CreateTenant(
        string slug = "parche", string mobile = OwnerMobile, string vertical = "fabricshop", string name = "Parche") =>
        ["create-tenant", "--name", name, "--slug", slug, "--vertical", vertical, "--owner-name", "Sara", "--owner-mobile", mobile];

    private static async Task<(int Exit, string Output)> Cli(CmsApp cms, params string[] args)
    {
        using var output = new StringWriter();
        var exit = 0;
        await cms.InScope(async services =>
            exit = await new CliRunner(services, TextReader.Null, output).RunAsync(args, Ct));
        return (exit, output.ToString());
    }

    private static string PasswordIn(string output) => PasswordLine().Match(output).Groups["password"].Value;

    private static async Task ShouldFail(CmsApp cms, string code, params string[] args)
    {
        var (exit, output) = await Cli(cms, args);
        exit.ShouldBe(CliRunner.Failed, output);
        output.ShouldContain($"error: {code}");
        output.ShouldNotContain("password of the");
    }

    // Rows of the tables that provisioning writes, without the SuperAdmin of the host.
    private static async Task<int[]> RowCounts(CmsApp cms)
    {
        int[] counts = [];
        await cms.InScope(async services =>
        {
            var db = services.GetRequiredService<OrakDbContext>();
            counts =
            [
                await db.Set<Tenant>().CountAsync(Ct),
                await db.Set<TenantDomain>().CountAsync(Ct),
                await db.Set<Subscription>().CountAsync(Ct),
                await db.Set<ApplicationUser>().CountAsync(u => u.TenantId != null, Ct),
                await db.Set<IdentityUserRole<Guid>>().CountAsync(Ct) - 1,
                await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM content.SiteSettings").SingleAsync(Ct),
                await db.Set<AuditLog>().CountAsync(a => a.TenantId != null, Ct),
            ];
        });
        return counts;
    }

    [Fact]
    public async Task CreateTenant_OwnerSignsInAndTheEmptySiteAnswers()
    {
        await using var cms = await CmsApp.StartAsync(sql);

        var (exit, output) = await Cli(cms, CreateTenant());

        exit.ShouldBe(CliRunner.Succeeded, output);
        output.ShouldContain("Site: parche.orak.localhost");
        output.ShouldContain("Login: https://cms.orak.localhost");
        output.ShouldNotContain(OwnerMobile);
        (await RowCounts(cms)).ShouldBe([1, 1, 1, 1, 1, 1, 2]);

        // The first login leads to changing the password, and nowhere else.
        var client = cms.Client();
        var password = PasswordIn(output);
        password.Length.ShouldBe(14);
        (await SignIn(client, OwnerMobile, password)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Target(await client.GetAsync("/settings", Ct)).ShouldStartWith("/account/change-password");

        await cms.InScope(async services =>
        {
            var db = services.GetRequiredService<OrakDbContext>();
            var tenant = await db.Set<Tenant>().SingleAsync(Ct);
            tenant.Vertical.ShouldBe(Vertical.FabricShop);
            tenant.Status.ShouldBe(TenantStatus.PendingSetup);
            (await db.Set<Subscription>().SingleAsync(Ct)).Status.ShouldBe(SubscriptionStatus.Trialing);

            using var _ = services.GetRequiredService<ITenantContext>().BeginScope(tenant.Id);
            (await db.Set<ShopSettings>().SingleAsync(Ct)).IsOnlineOrderingEnabled.ShouldBeFalse();
            (await db.Set<ShippingMethod>().SingleAsync(Ct)).IsActive.ShouldBeFalse();
            (await db.Set<StorePage>().OrderBy(p => p.SortOrder).ToListAsync(Ct))
                .Select(p => (p.Slug, p.Status, p.ShowInFooter)).ShouldBe(
                [
                    ("about", PublishStatus.Draft, true),
                    ("contact", PublishStatus.Draft, true),
                    ("terms", PublishStatus.Draft, true),
                    ("returns", PublishStatus.Draft, true),
                    ("privacy", PublishStatus.Draft, true),
                ]);
            var settings = await db.Set<SiteSettings>().SingleAsync(Ct);
            settings.BusinessName.ShouldBe("Parche");
            settings.NotificationMobile.ShouldBe(OwnerMobile);

            var audit = await db.Set<AuditLog>().Where(a => a.TenantId == tenant.Id).ToListAsync(Ct);
            audit.Select(a => a.Action).ShouldBe(["Tenant.Created", "User.Created"], ignoreOrder: true);
            audit.ShouldAllBe(a => !a.DetailsJson.Contains(OwnerMobile) && !a.DetailsJson.Contains(password));

            await using var publicApp = WebHosts.Host<PublicHost>(
                services.GetRequiredService<IConfiguration>().GetConnectionString("Orak")!);
            (await publicApp.CreateClient().GetStringAsync("http://parche.orak.localhost/", Ct))
                .ShouldContain("Parche</title>");
        });
    }

    [Fact]
    [Trait("Feature", "F-PLT-15")]
    [Trait("Feature", "F-PLT-17")]
    public async Task CreateTenant_ShopWithoutFabric_BeginsLikeAShopButNamesNoFabric()
    {
        await using var cms = await CmsApp.StartAsync(sql);

        (await Cli(cms, CreateTenant(vertical: "generalshop"))).Exit.ShouldBe(CliRunner.Succeeded);
        (await Cli(cms, CreateTenant("fabrics", "09121110032"))).Exit.ShouldBe(CliRunner.Succeeded);
        (await Cli(cms, CreateTenant("clothes", "09121110033", "clothingshop"))).Exit.ShouldBe(CliRunner.Succeeded);

        await cms.InScope(async services =>
        {
            var db = services.GetRequiredService<OrakDbContext>();
            var tenants = await db.Set<Tenant>().ToDictionaryAsync(t => t.Vertical, t => t.Id, Ct);
            (await Texts(Vertical.GeneralShop)).ShouldNotContain("پارچه");
            (await Texts(Vertical.FabricShop)).ShouldContain("پارچه بریده‌شده");
            var clothes = await Texts(Vertical.ClothingShop);
            clothes.ShouldNotContain("پارچه");
            clothes.ShouldContain("سایز");

            async Task<string> Texts(Vertical vertical)
            {
                using var _ = services.GetRequiredService<ITenantContext>().BeginScope(tenants[vertical]);
                (await db.Set<ShopSettings>().CountAsync(Ct)).ShouldBe(1);
                (await db.Set<ShippingMethod>().CountAsync(Ct)).ShouldBe(1);
                var pages = await db.Set<StorePage>().Select(p => p.Title + p.BodyHtml).ToListAsync(Ct);
                pages.Count.ShouldBe(5);
                return string.Concat(pages);
            }
        });
    }

    [Fact]
    public async Task CreateTenant_Refused_CreatesNothing()
    {
        await using var cms = await CmsApp.StartAsync(
            sql, configure: builder => builder.UseSetting("CmsHost", "panel.orak.localhost"));
        (await Cli(cms, CreateTenant())).Exit.ShouldBe(CliRunner.Succeeded);
        var before = await RowCounts(cms);

        await ShouldFail(cms, "platform.tenant.slug_taken", CreateTenant("PARCHE", "09121110032"));
        await ShouldFail(cms, "platform.tenant.slug_reserved", CreateTenant("admin", "09121110032"));
        await ShouldFail(cms, "platform.tenant.slug_reserved", CreateTenant("panel", "09121110032"));
        await ShouldFail(cms, "platform.tenant.slug_invalid", CreateTenant("two words", "09121110032"));
        await ShouldFail(cms, "platform.tenant.name_required", CreateTenant("other", "09121110032", name: " "));
        await ShouldFail(cms, "identity.user.mobile_taken", CreateTenant("other"));
        await ShouldFail(cms, "identity.user.mobile_invalid", CreateTenant("other", "123"));
        await ShouldFail(cms, "cli.vertical.unknown", CreateTenant("other", "09121110032", "3"));

        (await RowCounts(cms)).ShouldBe(before);
    }

    // The last step fails, after everything else was written.
    [Fact]
    public async Task CreateTenant_StarterContentFails_RollsEverythingBackAndCanBeRetried()
    {
        var template = new FailingTemplate();
        await using var cms = await CmsApp.StartAsync(
            sql, services: services => services.AddSingleton<IVerticalTemplate>(template));

        var failed = await Cli(cms, CreateTenant());
        failed.Exit.ShouldBe(CliRunner.Failed);
        failed.Output.ShouldNotContain("password of the owner");
        (await RowCounts(cms)).ShouldBe([0, 0, 0, 0, 0, 0, 0]);

        // A template of another vertical is not asked.
        (await Cli(cms, CreateTenant("cakes", "09121110032", "bakery"))).Exit.ShouldBe(CliRunner.Succeeded);
        template.Fails = false;
        (await Cli(cms, CreateTenant())).Exit.ShouldBe(CliRunner.Succeeded);
        template.Runs.ShouldBe(2);
    }

    [Fact]
    public async Task ActivateTenant_WorksOnce()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Cli(cms, CreateTenant());

        await ShouldFail(cms, "platform.tenant.not_found", "activate-tenant", "--slug", "other");
        (await Cli(cms, "activate-tenant", "--slug", "parche")).Exit.ShouldBe(CliRunner.Succeeded);
        await ShouldFail(cms, "platform.tenant.invalid_transition", "activate-tenant", "--slug", "parche");

        await cms.InScope(async services =>
        {
            var tenant = await services.GetRequiredService<OrakDbContext>().Set<Tenant>().SingleAsync(Ct);
            tenant.Status.ShouldBe(TenantStatus.Active);
            tenant.ActivatedAt.ShouldNotBeNull();
        });
    }

    [Fact]
    public async Task SetDomain_ReplacesThePrimaryAndKeepsTheOthersActive()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await Cli(cms, CreateTenant());
        await Cli(cms, CreateTenant("other", "09121110032"));

        (await Cli(cms, "set-domain", "--slug", "parche", "--domain", "parche.example")).Output
            .ShouldContain("Primary domain: parche.example");
        (await Cli(cms, "set-domain", "--domain", "WWW.Parche.example.", "--slug", "parche")).Output
            .ShouldContain("Primary domain: www.parche.example");
        (await Domains()).ShouldBe(
            ["parche.example:False", "parche.orak.localhost:False", "www.parche.example:True"], ignoreOrder: true);

        // Back to one that exists, and again to the one that is primary already.
        (await Cli(cms, "set-domain", "--slug", "parche", "--domain", "parche.example")).Exit.ShouldBe(CliRunner.Succeeded);
        (await Cli(cms, "set-domain", "--slug", "parche", "--domain", "parche.example")).Exit.ShouldBe(CliRunner.Succeeded);
        (await Domains()).ShouldBe(
            ["parche.example:True", "parche.orak.localhost:False", "www.parche.example:False"], ignoreOrder: true);

        await ShouldFail(cms, "platform.domain.taken", "set-domain", "--slug", "other", "--domain", "parche.example");
        await ShouldFail(cms, "platform.domain.invalid", "set-domain", "--slug", "other", "--domain", "localhost");
        await ShouldFail(cms, "platform.domain.on_platform", "set-domain", "--slug", "other", "--domain", "x.orak.localhost");
        await ShouldFail(cms, "platform.domain.on_platform", "set-domain", "--slug", "other", "--domain", "orak.localhost");
        await ShouldFail(cms, "platform.tenant.not_found", "set-domain", "--slug", "nobody", "--domain", "new.example");

        async Task<List<string>> Domains()
        {
            List<string> domains = [];
            await cms.InScope(async services =>
            {
                var rows = await services.GetRequiredService<OrakDbContext>().Set<TenantDomain>().AsNoTracking()
                    .Where(d => d.Hostname != "other.orak.localhost").ToListAsync(Ct);
                rows.ShouldAllBe(d => d.Status == DomainStatus.Active);
                domains = [.. rows.Select(d => $"{d.Hostname}:{d.IsPrimary}")];
            });
            return domains;
        }
    }

    [Fact]
    public async Task ResetOwnerPassword_ReplacesThePasswordAndEndsLockoutAndSessions()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await cms.CreateUser(OwnerMobile, Roles.TenantOwner);
        await cms.CreateUser("09121110032", Roles.TenantEditor);
        var session = cms.Client();
        await SignIn(session, OwnerMobile);
        (await session.GetAsync("/settings", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        for (var i = 0; i < 5; i++)
        {
            await SignIn(cms.Client(), OwnerMobile, "wrong-password");
        }

        var (exit, output) = await Cli(cms, "reset-owner-password", "--mobile", "+98 912 111 0031");

        exit.ShouldBe(CliRunner.Succeeded, output);
        var client = cms.Client();
        AuthCookie(await SignIn(client, OwnerMobile)).ShouldBeNull();
        AuthCookie(await SignIn(client, OwnerMobile, PasswordIn(output))).ShouldNotBeNull();
        Target(await client.GetAsync("/settings", Ct)).ShouldStartWith("/account/change-password");

        cms.Clock.Advance(TimeSpan.FromMinutes(6));
        Target(await session.GetAsync("/settings", Ct)).ShouldStartWith("/account/login");

        // Neither an editor, nor the SuperAdmin, nor a number without an account.
        await ShouldFail(cms, "identity.user.owner_not_found", "reset-owner-password", "--mobile", "09121110032");
        await ShouldFail(cms, "identity.user.owner_not_found", "reset-owner-password", "--mobile", Mobile);
        await ShouldFail(cms, "identity.user.owner_not_found", "reset-owner-password", "--mobile", "09121110039");

        await cms.InScope(async services =>
        {
            var entry = await services.GetRequiredService<OrakDbContext>().Set<AuditLog>()
                .SingleAsync(a => a.Action == "User.PasswordReset", Ct);
            entry.TenantId.ShouldNotBeNull();
            entry.DetailsJson.ShouldBe("{}");
        });
    }

    [Fact]
    [Trait("Feature", "F-IDN-09")]
    public async Task ResetSuperAdminPassword_GivesATemporaryPasswordAndEndsSessions()
    {
        await using var cms = await CmsApp.StartAsync(sql);
        await cms.CreateUser(OwnerMobile, Roles.TenantOwner);
        var session = cms.Client();
        await SignIn(session, Mobile);
        (await session.GetAsync("/platform", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var (exit, output) = await Cli(cms, "reset-superadmin-password", "--mobile", Mobile);

        exit.ShouldBe(CliRunner.Succeeded, output);
        var client = cms.Client();
        AuthCookie(await SignIn(client, Mobile)).ShouldBeNull();
        AuthCookie(await SignIn(client, Mobile, PasswordIn(output))).ShouldNotBeNull();
        Target(await client.GetAsync("/platform", Ct)).ShouldStartWith("/account/change-password");
        cms.Clock.Advance(TimeSpan.FromMinutes(6));
        Target(await session.GetAsync("/platform", Ct)).ShouldStartWith("/account/login");
        var entry = await cms.AuditEntry("User.PasswordReset");
        (entry.EntityId, entry.TenantId).ShouldBe((cms.SuperAdminId, null));

        await ShouldFail(cms, "identity.user.superadmin_not_found", "reset-superadmin-password", "--mobile", OwnerMobile);
        await ShouldFail(cms, "identity.user.superadmin_not_found", "reset-superadmin-password", "--mobile", "09121110039");
    }

    [Theory]
    [InlineData("create-tenant", "--slug", "parche")]
    [InlineData("activate-tenant")]
    [InlineData("activate-tenant", "--slug")]
    [InlineData("activate-tenant", "--slug", "a", "--slug", "b")]
    [InlineData("set-domain", "--slug", "a", "--host", "b")]
    [InlineData("reset-owner-password", "--mobile", "09121110031", "--password", "x")]
    public async Task WrongArguments_PrintTheUsage(params string[] args)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        using var output = new StringWriter();

        (await new CliRunner(services, TextReader.Null, output).RunAsync(args, Ct)).ShouldBe(CliRunner.InvalidUsage);

        CliRunner.IsCliCommand(args).ShouldBeTrue();
        output.ToString().ShouldContain("set-domain --slug <slug> --domain <domain>");
    }

    [GeneratedRegex(@"password of the (owner|SuperAdmin)[^:]*: (?<password>\S+)")]
    private static partial Regex PasswordLine();

    private sealed class FailingTemplate : IVerticalTemplate
    {
        public VerticalModule Module => VerticalModule.Shop;

        public bool Fails { get; set; } = true;

        public int Runs { get; private set; }

        public Task SeedAsync(VerticalDefinition vertical, CancellationToken cancellationToken)
        {
            Runs++;
            return Fails ? throw new InvalidOperationException("boom") : Task.CompletedTask;
        }
    }
}
