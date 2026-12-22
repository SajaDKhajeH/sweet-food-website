using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Platform.Services;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;
using static Orak.IntegrationTests.Infrastructure.LoginForm;

namespace Orak.IntegrationTests;

/// <summary>The Super Admin area, with the session of a real sign-in and the scope of a circuit.</summary>
public sealed class PlatformAreaTests(SqlServerFixture sql)
{
    private const string OwnerMobile = "09121110041";
    private const string OtherMobile = "09121110042";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Feature", "F-PLT-04")]
    public async Task Create_OwnerSignsInWithTheOneTimePassword_AndTheEntriesNameTheSuperAdmin()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        ProvisionedTenant created = null!;
        await As(cms, probe, Mobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();
            (await management.CheckSlugAsync("Parche", Ct)).Value.ShouldBe("parche.orak.localhost");

            created = (await management.CreateAsync("Parche", "Parche", Vertical.Shop, "Sara", "+98 912 111 0041", Ct)).Value;

            (await management.CheckSlugAsync("parche", Ct)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.slug_taken");
            (await management.CheckSlugAsync("cms", Ct)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.slug_reserved");
        });

        created.Hostname.ShouldBe("parche.orak.localhost");
        var owner = cms.Client();
        (await SignIn(owner, OwnerMobile, created.TemporaryPassword)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var entry = await cms.AuditEntry("Tenant.Created");
        entry.ActorUserId.ShouldBe(cms.SuperAdminId);
        entry.TenantId.ShouldBe(created.Id);
        entry.DetailsJson.ShouldNotContain(created.TemporaryPassword);
    }

    // A circuit keeps one scope for all of this, so nothing of a refused form may reach the next one.
    [Fact]
    [Trait("Feature", "F-PLT-04")]
    public async Task Create_RefusedThenCorrected_WorksInTheSameCircuit()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        await As(cms, probe, Mobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();
            async Task<string?> Create(string? name, string? slug, string? ownerName, string? mobile) =>
                (await management.CreateAsync(name, slug, Vertical.Shop, ownerName, mobile, Ct)).Error?.Code;

            (await Create(null, "one", "Sara", OwnerMobile)).ShouldBe("platform.tenant.name_required");
            (await Create("One", null, "Sara", OwnerMobile)).ShouldBe("platform.tenant.slug_invalid");
            (await Create("One", "one", null, OwnerMobile)).ShouldBe("identity.user.name_required");
            (await Create("One", "one", "Sara", null)).ShouldBe("identity.user.mobile_invalid");
            (await Create("One", "one", "Sara", Mobile)).ShouldBe("identity.user.mobile_taken");
            (await Create("One", "one", "Sara", OwnerMobile)).ShouldBeNull();
            (await Create("Two", "two", "Reza", OtherMobile)).ShouldBeNull();

            var list = (await services.GetRequiredService<PlatformTenantQueries>().ListAsync(new TenantFilter(), 1, Ct)).Value;
            list.Items.Select(t => t.Name).ShouldBe(["One", "Two"], ignoreOrder: true);
        });
    }

    [Fact]
    [Trait("Feature", "F-PLT-04")]
    public async Task List_FiltersSearchesAndPages()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        for (var i = 0; i < 26; i++)
        {
            await cms.CreateTenant(TenantStatus.Active, Vertical.Bakery);
        }

        var archived = await cms.CreateTenant(TenantStatus.Archived, Vertical.CookingTeacher);
        await As(cms, probe, Mobile, async services =>
        {
            await services.GetRequiredService<TenantManagement>()
                .CreateAsync("Parche Sara", "fabric", Vertical.Shop, "Sara", OwnerMobile, Ct);
            var queries = services.GetRequiredService<PlatformTenantQueries>();
            async Task<TenantPage> List(TenantFilter filter, int page = 1) => (await queries.ListAsync(filter, page, Ct)).Value;

            var first = await List(new TenantFilter());
            first.TotalCount.ShouldBe(28);
            first.Items.Count.ShouldBe(PlatformTenantQueries.PageSize);
            var second = await List(new TenantFilter(), 2);
            second.Items.Count.ShouldBe(3);
            second.Items[^1].Id.ShouldBe(archived);
            first.Items.Concat(second.Items).Select(t => t.Id).Distinct().Count().ShouldBe(28);
            (await List(new TenantFilter(), 3)).Items.ShouldBeEmpty();

            foreach (var filter in new[]
            {
                new TenantFilter("che sar"),
                new TenantFilter("FABRIC"),
                new TenantFilter("fabric.orak"),
                new TenantFilter(Vertical: Vertical.Shop),
                new TenantFilter(Status: TenantStatus.PendingSetup),
            })
            {
                var found = (await List(filter)).Items.ShouldHaveSingleItem(filter.ToString());
                found.PrimaryHost.ShouldBe("fabric.orak.localhost");
            }

            (await List(new TenantFilter("fabric", Vertical.Bakery))).TotalCount.ShouldBe(0);
        });
    }

    [Fact]
    [Trait("Feature", "F-PLT-04")]
    public async Task Details_ShowDomainsAndOwner_AndRenameLeavesTheSiteAlone()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        await As(cms, probe, Mobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();
            var id = (await management.CreateAsync("Parche", "parche", Vertical.Shop, "Sara", OwnerMobile, Ct)).Value.Id;

            (await management.RenameAsync(id, " Parche Sara ", Ct)).IsSuccess.ShouldBeTrue();
            (await management.RenameAsync(id, "Parche Sara", Ct)).IsSuccess.ShouldBeTrue();
            (await management.RenameAsync(Guid.NewGuid(), "Nobody", Ct)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.not_found");

            var file = (await services.GetRequiredService<PlatformTenantQueries>().GetAsync(id, Ct)).Value;
            file.Name.ShouldBe("Parche Sara");
            file.Domains.ShouldBe([new TenantFileDomain("parche.orak.localhost", true, true)]);
            var owner = (await services.GetRequiredService<PlatformUserQueries>().ListOwnersAsync(id, Ct)).Value.ShouldHaveSingleItem();
            owner.ShouldBe(new OwnerContact("Sara", OwnerMobile, null));
        });

        // Once: the second one changed nothing.
        (await cms.AuditEntry("Tenant.Renamed")).ActorUserId.ShouldBe(cms.SuperAdminId);
    }

    [Fact]
    [Trait("Feature", "F-PLT-05")]
    public async Task SuspendArchiveReactivate_CloseAndReopenTheSiteAndTheCms()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        ProvisionedTenant created = null!;
        await As(cms, probe, Mobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();
            created = (await management.CreateAsync("Parche", "parche", Vertical.Shop, "Sara", OwnerMobile, Ct)).Value;
            (await management.ActivateAsync(created.Id, Ct)).IsSuccess.ShouldBeTrue();
        });
        await cms.CreateUser(OtherMobile, Roles.TenantEditor, tenantId: created.Id);
        var session = cms.Client();
        (await SignIn(session, OtherMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await session.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SiteStatus(cms)).ShouldBe(HttpStatusCode.OK);

        await Change((m, id) => m.SuspendAsync(id, " Unpaid ", Ct));

        (await SiteStatus(cms)).ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await SignIn(cms.Client(), OtherMobile)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await cms.LoginEntries()).ShouldContain(a => a.DetailsJson == """{"reason":"tenant_status"}""");
        cms.Clock.Advance(cms.SecurityStampInterval + TimeSpan.FromSeconds(1));
        Target(await session.GetAsync("/", Ct)).ShouldStartWith(LoginPath);

        await Change((m, id) => m.ArchiveAsync(id, "Gone", Ct));

        (await SiteStatus(cms)).ShouldBe(HttpStatusCode.NotFound);
        (await SignIn(cms.Client(), OtherMobile)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await Change((m, id) => m.ReactivateAsync(id, "Paid", Ct));

        (await SiteStatus(cms)).ShouldBe(HttpStatusCode.OK);
        (await SignIn(cms.Client(), OtherMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        foreach (var (action, reason) in new[]
        {
            ("Tenant.Suspended", "Unpaid"), ("Tenant.Archived", "Gone"), ("Tenant.Reactivated", "Paid"),
        })
        {
            var entry = await cms.AuditEntry(action);
            entry.TenantId.ShouldBe(created.Id);
            entry.ActorUserId.ShouldBe(cms.SuperAdminId);
            entry.DetailsJson.ShouldBe($$"""{"reason":"{{reason}}"}""");
        }

        Task Change(Func<TenantManagement, Guid, Task<Result>> change) => As(cms, probe, Mobile, async services =>
            (await change(services.GetRequiredService<TenantManagement>(), created.Id)).IsSuccess.ShouldBeTrue());
    }

    [Fact]
    [Trait("Feature", "F-PLT-05")]
    public async Task StatusChange_WithoutAReason_ChangesNothing()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        var id = await cms.CreateTenant();
        await As(cms, probe, Mobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();

            (await management.SuspendAsync(id, " ", Ct)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.reason_required");
            (await management.ArchiveAsync(id, null, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.reason_required");
            (await management.ReactivateAsync(id, "x", Ct)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.invalid_transition");

            (await services.GetRequiredService<PlatformTenantQueries>().GetAsync(id, Ct)).Value.Status.ShouldBe(TenantStatus.Active);
        });
        (await cms.Query(db => db.Set<AuditLog>().CountAsync(a => a.Action.StartsWith("Tenant."), Ct))).ShouldBe(0);
    }

    [Theory]
    [Trait("Feature", "F-PLT-04")]
    [Trait("Feature", "F-PLT-05")]
    [Trait("Feature", "F-PLT-07")]
    [InlineData(Roles.TenantOwner)]
    [InlineData(Roles.TenantEditor)]
    public async Task Services_AnyoneButASuperAdmin_AreRefused(string role)
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        var user = await cms.CreateUser(OwnerMobile, role);
        var tenant = await cms.TenantOf(user);
        await As(cms, probe, OwnerMobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();
            var tenants = services.GetRequiredService<PlatformTenantQueries>();
            var users = services.GetRequiredService<PlatformUserQueries>();
            Result[] results =
            [
                await management.CheckSlugAsync("one", Ct),
                await management.CreateAsync("One", "one", Vertical.Shop, "Reza", OtherMobile, Ct),
                await management.RenameAsync(tenant, "Mine", Ct),
                await management.ActivateAsync(tenant, Ct),
                await management.SuspendAsync(tenant, "x", Ct),
                await management.ArchiveAsync(tenant, "x", Ct),
                await management.ReactivateAsync(tenant, "x", Ct),
                await tenants.ListAsync(new TenantFilter(), 1, Ct),
                await tenants.GetAsync(tenant, Ct),
                await users.ListOwnersAsync(tenant, Ct),
                await users.NamesAsync([user], Ct),
                await users.FindAsync(OwnerMobile, Ct),
                await services.GetRequiredService<AuditLogReader>().ListAsync(new AuditFilter(), 1, Ct),
            ];

            results.ShouldAllBe(r => r.Error != null && r.Error.Code == "identity.access.denied");
        });
        (await cms.Query(db => db.Set<Tenant>().CountAsync(Ct))).ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-PLT-02")]
    public async Task Pages_OpenToTheSuperAdminOnly()
    {
        var (cms, _) = await Ready();
        await using var disposal = cms;
        await cms.CreateUser(OwnerMobile, Roles.TenantOwner);
        var tenant = await cms.CreateTenant();
        string[] paths = ["/platform", "/platform/tenants/new", $"/platform/tenants/{tenant}", "/platform/audit"];
        var admin = cms.Client();
        (await SignIn(admin)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var owner = cms.Client();
        (await SignIn(owner, OwnerMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        foreach (var path in paths)
        {
            var page = await admin.GetAsync(path, Ct);
            page.StatusCode.ShouldBe(HttpStatusCode.OK, path);
            (await page.Content.ReadAsStringAsync(Ct)).ShouldContain("href=\"/platform/audit\"", customMessage: path);
            (await owner.GetAsync(path, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            Target(await cms.Client().GetAsync(path, Ct)).ShouldStartWith(LoginPath, customMessage: path);
        }
    }

    [Fact]
    [Trait("Feature", "F-PLT-02")]
    public async Task AddressList_RefusesTheSuperAdminFromElsewhereAndNobodyElse()
    {
        await using var cms = await CmsApp.StartAsync(sql, configure: builder =>
        {
            builder.UseSetting("Security:SuperAdminAddresses:0", "192.0.2.7");
            builder.UseSetting("Security:SuperAdminAddresses:1", "198.51.100.0/24");
        });
        await cms.CreateUser(OwnerMobile, Roles.TenantOwner);
        var admin = cms.Client();
        (await SignIn(admin)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var owner = cms.Client();
        (await SignIn(owner, OwnerMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        (await Get(admin, "/platform", "192.0.2.7")).ShouldBe(HttpStatusCode.OK);
        (await Get(admin, "/platform", "198.51.100.200")).ShouldBe(HttpStatusCode.OK);
        (await Get(admin, "/platform", "::ffff:192.0.2.7")).ShouldBe(HttpStatusCode.OK);
        (await Get(admin, "/platform", "192.0.2.8")).ShouldBe(HttpStatusCode.NotFound);
        (await Get(admin, "/_blazor/negotiate", "192.0.2.8")).ShouldBe(HttpStatusCode.NotFound);
        (await Get(admin, LoginPath, "192.0.2.8")).ShouldBe(HttpStatusCode.OK);
        (await Get(owner, "/", "192.0.2.8")).ShouldBe(HttpStatusCode.OK);

        static async Task<HttpStatusCode> Get(HttpClient client, string path, string address)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add(RemoteAddressFilter.Header, address);
            return (await client.SendAsync(request, Ct)).StatusCode;
        }
    }

    [Fact]
    [Trait("Feature", "F-PLT-02")]
    public async Task AddressList_WithAnythingElse_StopsTheStart()
    {
        await using var app = WebHosts.Host<Orak.Web.Cms.CmsHost>(
            sql.ConnectionString(SqlServerFixture.UniqueName("gate")),
            configure: builder => builder.UseSetting("Security:SuperAdminAddresses:0", "office"));

        Should.Throw<Exception>(() => app.CreateClient()).ToString().ShouldContain("SuperAdminAddresses");
    }

    [Fact]
    [Trait("Feature", "F-PLT-07")]
    public async Task AuditLog_FiltersByTenantUserActionAndTime()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        await As(cms, probe, Mobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();
            var id = (await management.CreateAsync("Parche", "parche", Vertical.Shop, "Sara", OwnerMobile, Ct)).Value.Id;
            await management.CreateAsync("Other", "other", Vertical.Shop, "Reza", OtherMobile, Ct);
            var users = services.GetRequiredService<PlatformUserQueries>();
            var sara = (await users.FindAsync("0912 111 0041", Ct)).Value;
            (await users.FindAsync("09350000000", Ct)).Error.ShouldNotBeNull().Code.ShouldBe("identity.user.not_found");
            (await users.NamesAsync([sara, Guid.NewGuid()], Ct)).Value.ShouldHaveSingleItem().Value.ShouldBe("Sara");

            cms.Clock.Advance(TimeSpan.FromDays(3));
            await management.SuspendAsync(id, "Unpaid", Ct);
            var log = services.GetRequiredService<AuditLogReader>();
            async Task<string[]> Actions(AuditFilter filter) =>
                [.. (await log.ListAsync(filter, 1, Ct)).Value.Items.Select(i => i.Action)];

            var newest = (await log.ListAsync(new AuditFilter(), 1, Ct)).Value.Items[0];
            newest.Action.ShouldBe("Tenant.Suspended");
            newest.TenantName.ShouldBe("Parche");
            newest.ActorUserId.ShouldBe(cms.SuperAdminId);
            newest.Details["reason"].ShouldBe("Unpaid");
            (await Actions(new AuditFilter(TenantSlug: "Parche"))).ShouldBe(
                ["Tenant.Suspended", "User.Created", "Tenant.Created"], ignoreOrder: true);
            (await Actions(new AuditFilter(TenantSlug: "missing"))).ShouldBeEmpty();
            (await Actions(new AuditFilter(UserId: sara))).ShouldBe(["User.Created"]);
            (await Actions(new AuditFilter(Action: "Tenant.Created"))).Length.ShouldBe(2);
            (await Actions(new AuditFilter(Period: AuditPeriod.Today))).ShouldBe(["Tenant.Suspended"]);
            (await Actions(new AuditFilter(Period: AuditPeriod.Week))).Length.ShouldBeGreaterThan(4);
        });
    }

    [Fact]
    [Trait("Feature", "F-PLT-07")]
    public async Task AuditLog_ManyEntries_ArePagedWithoutGapsOrRepeats()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        await As(cms, probe, Mobile, async services =>
        {
            var account = Guid.CreateVersion7();
            for (var i = 0; i < 26; i++)
            {
                services.GetRequiredService<IAuditService>().Record(new AuditEntry("User.PasswordReset", "ApplicationUser", account));

                // Some share their instant, as the entries of one change do.
                cms.Clock.Advance(TimeSpan.FromSeconds(i % 2));
            }

            await services.GetRequiredService<OrakDbContext>().SaveChangesAsync(Ct);
            var log = services.GetRequiredService<AuditLogReader>();
            var filter = new AuditFilter(Action: "User.PasswordReset");
            var first = (await log.ListAsync(filter, 1, Ct)).Value;
            var second = (await log.ListAsync(filter, 2, Ct)).Value;

            first.TotalCount.ShouldBe(26);
            first.Items.Count.ShouldBe(AuditLogReader.PageSize);
            second.Items.ShouldHaveSingleItem();
            first.Items.Concat(second.Items).Select(i => i.At).ShouldBeInOrder(SortDirection.Descending);
            first.Items.Concat(second.Items).Select(i => i.Id).Distinct().Count().ShouldBe(26);
            first.Items.ShouldAllBe(i => i.AccountId == account && i.TenantId == null);
        });
    }

    private async Task<(CmsApp Cms, SessionProbe Probe)> Ready()
    {
        var probe = new SessionProbe();
        return (await CmsApp.StartAsync(sql, services: services => services.AddSingleton<IStartupFilter>(probe)), probe);
    }

    // The scope of a circuit that this user has opened.
    private static async Task As(CmsApp cms, SessionProbe probe, string mobile, Func<IServiceProvider, Task> action)
    {
        var client = cms.Client();
        (await SignIn(client, mobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        await client.GetAsync(LoginPath, Ct);
        var principal = probe.User;
        await cms.InScope(async services =>
        {
            (await services.GetRequiredService<CircuitSession>().StartAsync(principal, Ct)).ShouldBeTrue();
            await action(services);
        });
    }

    // A new public app each time, because each remembers a host for a minute.
    private static async Task<HttpStatusCode> SiteStatus(CmsApp cms)
    {
        var status = HttpStatusCode.Unused;
        await cms.InScope(async services =>
        {
            await using var site = WebHosts.Host<PublicHost>(
                services.GetRequiredService<IConfiguration>().GetConnectionString("Orak")!);
            status = (await site.CreateClient().GetAsync("http://parche.orak.localhost/", Ct)).StatusCode;
        });
        return status;
    }
}
