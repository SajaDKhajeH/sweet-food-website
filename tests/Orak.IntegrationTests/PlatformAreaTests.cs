using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Forms.Services;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Platform.Services;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.Persistence.Caching;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Cms.Export;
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

            created = (await management.CreateAsync("Parche", "Parche", Vertical.FabricShop, "Sara", "+98 912 111 0041", Ct)).Value;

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
                (await management.CreateAsync(name, slug, Vertical.FabricShop, ownerName, mobile, Ct)).Error?.Code;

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
                .CreateAsync("Parche Sara", "fabric", Vertical.FabricShop, "Sara", OwnerMobile, Ct);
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
                new TenantFilter(Vertical: Vertical.FabricShop),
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
            var id = (await management.CreateAsync("Parche", "parche", Vertical.FabricShop, "Sara", OwnerMobile, Ct)).Value.Id;

            (await management.RenameAsync(id, " Parche Sara ", Ct)).IsSuccess.ShouldBeTrue();
            (await management.RenameAsync(id, "Parche Sara", Ct)).IsSuccess.ShouldBeTrue();
            (await management.RenameAsync(Guid.NewGuid(), "Nobody", Ct)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.not_found");

            var file = (await services.GetRequiredService<PlatformTenantQueries>().GetAsync(id, Ct)).Value;
            file.Name.ShouldBe("Parche Sara");
            file.Domains.ShouldBe([new TenantFileDomain("parche.orak.localhost", true, true)]);
            var owner = (await services.GetRequiredService<PlatformUserQueries>().ListOwnersAsync(id, Ct)).Value.ShouldHaveSingleItem();
            owner.ShouldBe(new OwnerContact(owner.Id, "Sara", OwnerMobile, null));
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
            created = (await management.CreateAsync("Parche", "parche", Vertical.FabricShop, "Sara", OwnerMobile, Ct)).Value;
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
                await management.CreateAsync("One", "one", Vertical.FabricShop, "Reza", OtherMobile, Ct),
                await management.RenameAsync(tenant, "Mine", Ct),
                await management.ChangeSlugAsync(tenant, "mine", Ct),
                await services.GetRequiredService<OwnerMobileService>().ChangeAsync(tenant, user, OtherMobile, Ct),
                await services.GetRequiredService<OwnerMobileService>().FreeAsync(tenant, user, Ct),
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
                await services.GetRequiredService<PlatformSettingsService>().GetAsync(Ct),
                await services.GetRequiredService<PlatformSettingsService>().SaveAsync(new() { FooterCreditText = "Mine" }, Ct),
            ];

            results.ShouldAllBe(r => r.Error != null && r.Error.Code == "identity.access.denied");
        });
        (await cms.Query(db => db.Set<Tenant>().CountAsync(Ct))).ShouldBe(1);
        (await cms.Query(db => db.Set<PlatformSettings>().CountAsync(Ct))).ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-PLT-14")]
    public async Task FooterCredit_IsSavedForAllSites_AndEachActiveOneIsToldToMakeItsPagesAnew()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        Guid[] active = [await cms.CreateTenant(), await cms.CreateTenant()];
        await cms.CreateTenant(TenantStatus.Suspended);
        await As(cms, probe, Mobile, async services =>
        {
            var settings = services.GetRequiredService<PlatformSettingsService>();
            var reader = services.GetRequiredService<IFooterCreditReader>();
            (await reader.FindAsync(Ct)).ShouldBeNull();
            var form = (await settings.GetAsync(Ct)).Value;
            form.Version.ShouldBeNull();

            (form.FooterCreditText, form.FooterCreditLink) = (" Made by ORAK ", " https://example.ir/ ");
            var saved = (await settings.SaveAsync(form, Ct)).Value;

            (await reader.FindAsync(Ct)).ShouldBe(new FooterCredit("Made by ORAK", "https://example.ir/"));
            (await ToldSites(services)).ShouldBe(active, ignoreOrder: true);

            // Nothing new, so nothing happens.
            saved = (await settings.SaveAsync(saved, Ct)).Value;
            (await ToldSites(services)).Count.ShouldBe(2);

            // The form of somebody who opened it before.
            (await settings.SaveAsync(form, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("platform.settings.conflict");

            saved.FooterCreditLink = " ";
            (await settings.SaveAsync(saved, Ct)).IsSuccess.ShouldBeTrue();
            (await reader.FindAsync(Ct)).ShouldBe(new FooterCredit("Made by ORAK", null));
        });

        var entries = await cms.Query(db => db.Set<AuditLog>()
            .Where(a => a.Action == "PlatformSettings.FooterCreditChanged").ToListAsync(Ct));
        entries.ShouldAllBe(e => e.TenantId == null && e.ActorUserId == cms.SuperAdminId);
        entries.Select(e => e.DetailsJson).ShouldBe(
            ["""{"from":"-","to":"Made by ORAK","link":"https://example.ir/"}""", """{"name":"Made by ORAK","link":"-"}"""],
            ignoreOrder: true);

        static Task<List<Guid>> ToldSites(IServiceProvider services) => services.GetRequiredService<OrakDbContext>()
            .Set<CacheInvalidation>().IgnoreQueryFilters().Where(c => c.Tag == CacheTags.Pages).Select(c => c.TenantId).ToListAsync(Ct);
    }

    [Theory]
    [Trait("Feature", "F-PLT-14")]
    [InlineData(" ", null, "FooterCreditText")]
    [InlineData("ORAK", "javascript:alert(1)", "FooterCreditLink")]
    [InlineData("ORAK", "http://example.ir", "FooterCreditLink")]
    [InlineData("ORAK", "example.ir", "FooterCreditLink")]
    [InlineData(null, "/shop", "FooterCreditText", "FooterCreditLink")]
    public async Task FooterCredit_ThatCannotBeShown_IsRefusedAtItsField(string? text, string? link, params string[] fields)
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        await As(cms, probe, Mobile, async services =>
        {
            var error = (await services.GetRequiredService<PlatformSettingsService>()
                .SaveAsync(new() { FooterCreditText = text, FooterCreditLink = link }, Ct)).Error.ShouldNotBeNull();

            error.Others.Prepend(error).Select(e => e.Details!["field"]).ShouldBe(fields);
            (await services.GetRequiredService<IFooterCreditReader>().FindAsync(Ct)).ShouldBeNull();
        });
    }

    [Fact]
    [Trait("Feature", "F-CNT-23")]
    public async Task SupportContact_IsForEveryTenant_AndLeavesThePagesOfTheSitesAlone()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        await cms.CreateTenant();
        await As(cms, probe, Mobile, async services =>
        {
            var settings = services.GetRequiredService<PlatformSettingsService>();
            var reader = services.GetRequiredService<ISupportContactReader>();
            (await reader.FindAsync(Ct)).ShouldBeNull();
            var saved = (await settings.SaveAsync(new() { FooterCreditText = "ORAK" }, Ct)).Value;
            (await reader.FindAsync(Ct)).ShouldBeNull();
            var told = await Told(services);

            (saved.SupportPhone, saved.SupportLink) = ("+98 (912) 345-6789", " https://example.ir/chat ");
            saved = (await settings.SaveAsync(saved, Ct)).Value;

            (await reader.FindAsync(Ct)).ShouldBe(new SupportContact("09123456789", "https://example.ir/chat"));
            (await services.GetRequiredService<IFooterCreditReader>().FindAsync(Ct)).ShouldBe(new FooterCredit("ORAK", null));
            (await Told(services)).ShouldBe(told);

            (saved.SupportPhone, saved.SupportLink) = ("021-12345678", null);
            saved = (await settings.SaveAsync(saved, Ct)).Value;
            (await reader.FindAsync(Ct)).ShouldBe(new SupportContact("02112345678", null));

            (saved.SupportPhone, saved.SupportLink) = ("12345", "javascript:alert(1)");
            var error = (await settings.SaveAsync(saved, Ct)).Error.ShouldNotBeNull();
            error.Others.Prepend(error).Select(e => e.Details!["field"]).ShouldBe(["SupportPhone", "SupportLink"]);

            (saved.SupportPhone, saved.SupportLink) = (" ", null);
            (await settings.SaveAsync(saved, Ct)).IsSuccess.ShouldBeTrue();
            (await reader.FindAsync(Ct)).ShouldBeNull();
        });

        // Never with the number.
        var entries = await cms.Query(db => db.Set<AuditLog>()
            .Where(a => a.Action == "PlatformSettings.SupportContactChanged").Select(a => a.DetailsJson).ToListAsync(Ct));
        entries.ShouldBe(["""{"link":"https://example.ir/chat"}""", """{"link":"-"}""", """{"link":"-"}"""], ignoreOrder: true);

        static Task<int> Told(IServiceProvider services) => services.GetRequiredService<OrakDbContext>()
            .Set<CacheInvalidation>().IgnoreQueryFilters().CountAsync(Ct);
    }

    [Fact]
    [Trait("Feature", "F-PLT-10")]
    public async Task ActivityOfASite_HasWhatPeopleDidThereAndNothingElse()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        var (id, password) = await CreateShop(cms, probe);
        var other = await cms.CreateTenant();
        var editor = await cms.CreateUser(OtherMobile, Roles.TenantEditor, tenantId: id);
        await cms.InScope(async services =>
        {
            using var platform = services.GetRequiredService<IPlatformOperationScope>().Begin();
            var audit = services.GetRequiredService<IAuditService>();
            foreach (var tenant in new[] { id, other })
            {
                using var scope = services.GetRequiredService<ITenantContext>().BeginScope(tenant);

                // By the system itself.
                audit.Record(new AuditEntry("Order.Expired", "Order", Guid.NewGuid()));
                await services.GetRequiredService<OrakDbContext>().SaveChangesAsync(Ct);
            }
        });

        await FirstSignIn(cms, OwnerMobile, password);
        await As(cms, probe, OwnerMobile, async services =>
        {
            using (services.GetRequiredService<IPlatformOperationScope>().Begin())
            {
                services.GetRequiredService<IAuditService>().Record(new AuditEntry("StorePage.Deleted", "StorePage", Guid.NewGuid()));
                await services.GetRequiredService<OrakDbContext>().SaveChangesAsync(Ct);
            }

            var reader = services.GetRequiredService<TenantAuditReader>();
            var all = (await reader.ListAsync(null, AuditPeriod.All, 1, Ct)).Value.Items.Select(i => i.Action).ToList();
            all.ShouldContain("StorePage.Deleted");
            all.ShouldContain("User.Created");
            all.ShouldNotContain("Order.Expired");
            all.ShouldNotContain(a => a.StartsWith("Tenant.", StringComparison.Ordinal));
            (await reader.ListAsync(editor, AuditPeriod.All, 1, Ct)).Value.Items.ShouldBeEmpty();
        });
        await As(cms, probe, OtherMobile, async services => (await services.GetRequiredService<TenantAuditReader>()
            .ListAsync(null, AuditPeriod.All, 1, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("identity.access.denied"));
    }

    [Fact]
    [Trait("Feature", "F-PLT-11")]
    public async Task OwnerPassword_IsResetForTheOwnerOfThatSiteOnly()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        var (id, _) = await CreateShop(cms, probe);
        var elsewhere = await cms.CreateTenant();
        var editor = await cms.CreateUser(OtherMobile, Roles.TenantEditor, tenantId: id);
        var temporary = string.Empty;
        await As(cms, probe, Mobile, async services =>
        {
            var passwords = services.GetRequiredService<OwnerPasswordService>();
            var owner = (await services.GetRequiredService<PlatformUserQueries>().ListOwnersAsync(id, Ct)).Value.ShouldHaveSingleItem().Id;
            foreach (var (tenant, user) in new[] { (elsewhere, owner), (id, editor), (id, cms.SuperAdminId), (id, Guid.NewGuid()) })
            {
                (await passwords.ResetAsync(tenant, user, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("identity.user.owner_not_found");
            }

            temporary = (await passwords.ResetAsync(id, owner, Ct)).Value;
        });

        Target(await SignIn(cms.Client(), OwnerMobile, temporary)).ShouldNotStartWith(LoginPath);
        (await cms.AuditEntry("User.PasswordReset")).DetailsJson.ShouldNotContain(temporary);
        await FirstSignIn(cms, OwnerMobile, temporary);
        await As(cms, probe, OwnerMobile, async services => (await services.GetRequiredService<OwnerPasswordService>()
            .ResetAsync(id, cms.SuperAdminId, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("identity.access.denied"));
    }

    [Fact]
    [Trait("Feature", "F-PLT-16")]
    public async Task Slug_ChangesDuringTheSetup_AndTheOldAddressIsFree()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        var (id, _) = await CreateShop(cms, probe);
        await As(cms, probe, Mobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();
            async Task<string?> Change(string? slug) => (await management.ChangeSlugAsync(id, slug, Ct)).Error?.Code;
            async Task<IReadOnlyList<TenantFileDomain>> Domains() =>
                (await services.GetRequiredService<PlatformTenantQueries>().GetAsync(id, Ct)).Value.Domains;
            await management.CreateAsync("Two", "two", Vertical.FabricShop, "Reza", OtherMobile, Ct);

            (await Change("two")).ShouldBe("platform.tenant.slug_taken");
            (await Change("cms")).ShouldBe("platform.tenant.slug_reserved");
            (await Change("fabric.orak.localhost")).ShouldBe("platform.tenant.slug_invalid");
            (await Change("parche")).ShouldBeNull();
            (await management.ChangeSlugAsync(Guid.NewGuid(), "new", Ct)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.not_found");
            (await Domains()).ShouldBe([new("parche.orak.localhost", true, true)]);

            // Beside a domain of the customer, which stays the primary one.
            (await management.SetPrimaryDomainAsync(id, "parche.example", Ct)).Error.ShouldBeNull();
            (await Change(" Fabric ")).ShouldBeNull();

            (await Domains()).ShouldBe([new("parche.example", true, true), new("fabric.orak.localhost", false, true)]);
            (await management.CheckSlugAsync("parche", Ct)).IsSuccess.ShouldBeTrue();
            (await SiteStatus(cms)).ShouldBe(HttpStatusCode.NotFound);
            (await SiteStatus(cms, "parche.example")).ShouldNotBe(HttpStatusCode.NotFound);

            (await management.ActivateAsync(id, Ct)).IsSuccess.ShouldBeTrue();
            (await Change("later")).ShouldBe("platform.tenant.slug_fixed");
            await management.SuspendAsync(id, "x", Ct);
            (await Change("later")).ShouldBe("platform.tenant.slug_fixed");
            (await Domains()).Count.ShouldBe(2);
        });

        var entry = await cms.AuditEntry("Tenant.SlugChanged");
        (entry.TenantId, entry.ActorUserId).ShouldBe((id, cms.SuperAdminId));
        entry.DetailsJson.ShouldBe("""{"from":"parche","to":"fabric"}""");
    }

    [Fact]
    [Trait("Feature", "F-PLT-16")]
    public async Task OwnerMobile_Changed_ClosesTheOldWayIn()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        var (id, password) = await CreateShop(cms, probe);
        await FirstSignIn(cms, OwnerMobile, password);
        var editor = await cms.CreateUser("09121110043", Roles.TenantEditor, tenantId: id);
        var elsewhere = await cms.CreateTenant();
        var session = cms.Client();
        (await SignIn(session, OwnerMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await session.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var temporary = string.Empty;
        await As(cms, probe, Mobile, async services =>
        {
            var mobiles = services.GetRequiredService<OwnerMobileService>();
            var owner = await OwnerOf(services, id);
            async Task<string?> Change(string? mobile) => (await mobiles.ChangeAsync(id, owner.Id, mobile, Ct)).Error?.Code;

            foreach (var (tenant, user) in new[] { (elsewhere, owner.Id), (id, editor), (id, cms.SuperAdminId), (id, Guid.NewGuid()) })
            {
                (await mobiles.ChangeAsync(tenant, user, OtherMobile, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("identity.user.owner_not_found");
                (await mobiles.FreeAsync(tenant, user, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("identity.user.owner_not_found");
            }

            // Of nobody, of somebody else, of the platform, and the one there is.
            (await Change("0912")).ShouldBe("identity.user.mobile_invalid");
            (await Change("09121110043")).ShouldBe("identity.user.mobile_taken");
            (await Change(Mobile)).ShouldBe("identity.user.mobile_taken");
            (await Change("+98 912 111 0041")).ShouldBe("identity.user.mobile_same");
            (await mobiles.FreeAsync(id, owner.Id, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("identity.user.site_not_archived");
            (await OwnerOf(services, id)).Mobile.ShouldBe(OwnerMobile);
        });
        (await SignIn(cms.Client(), OwnerMobile)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        await As(cms, probe, Mobile, async services =>
        {
            var owner = await OwnerOf(services, id);
            temporary = (await services.GetRequiredService<OwnerMobileService>().ChangeAsync(id, owner.Id, "0912 111 0042", Ct)).Value;
            (await OwnerOf(services, id)).Mobile.ShouldBe(OtherMobile);
        });

        (await SignIn(cms.Client(), OwnerMobile)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SignIn(cms.Client(), OtherMobile)).StatusCode.ShouldBe(HttpStatusCode.OK);
        Target(await SignIn(cms.Client(), OtherMobile, temporary)).ShouldNotStartWith(LoginPath);
        cms.Clock.Advance(cms.SecurityStampInterval + TimeSpan.FromSeconds(1));
        Target(await session.GetAsync("/", Ct)).ShouldStartWith(LoginPath);
        var entry = await cms.AuditEntry("User.MobileChanged");
        (entry.TenantId, entry.ActorUserId).ShouldBe((id, cms.SuperAdminId));
        (entry.DetailsJson ?? string.Empty).ShouldNotContain("0912");
    }

    [Fact]
    [Trait("Feature", "F-PLT-16")]
    public async Task OwnerMobile_OfAnArchivedSite_IsFreedForAnotherOne()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        var (id, password) = await CreateShop(cms, probe);
        await FirstSignIn(cms, OwnerMobile, password);
        await As(cms, probe, Mobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();
            var mobiles = services.GetRequiredService<OwnerMobileService>();
            var owner = await OwnerOf(services, id);
            async Task<Result<ProvisionedTenant>> Again() =>
                await management.CreateAsync("Studio", "studio", Vertical.Studio, "Sara", OwnerMobile, Ct);
            (await management.ArchiveAsync(id, "Wrong address", Ct)).IsSuccess.ShouldBeTrue();
            (await Again()).Error.ShouldNotBeNull().Code.ShouldBe("identity.user.mobile_taken");

            (await mobiles.FreeAsync(id, owner.Id, Ct)).Error.ShouldBeNull();
            (await mobiles.FreeAsync(id, owner.Id, Ct)).Error.ShouldBeNull();

            (await OwnerOf(services, id)).ShouldBe(owner with { Mobile = null });
            var second = (await Again()).Value;
            (await OwnerOf(services, second.Id)).Mobile.ShouldBe(OwnerMobile);

            // Open again, the first site has an owner without a way in, until there is a number.
            (await management.ReactivateAsync(id, "x", Ct)).IsSuccess.ShouldBeTrue();
            (await mobiles.ChangeAsync(id, owner.Id, OwnerMobile, Ct)).Error.ShouldNotBeNull().Code.ShouldBe("identity.user.mobile_taken");
            (await OwnerOf(services, id)).Mobile.ShouldBeNull();
        });

        // The number opens the new site only, and not with the password of the old one.
        (await SignIn(cms.Client(), OwnerMobile)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var freed = await cms.Query(db => db.Set<ApplicationUser>().Where(u => u.TenantId == id).Select(u => u.UserName!).SingleAsync(Ct));
        (await SignIn(cms.Client(), freed)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var temporary = string.Empty;
        await As(cms, probe, Mobile, async services =>
        {
            var owner = await OwnerOf(services, id);
            temporary = (await services.GetRequiredService<OwnerMobileService>().ChangeAsync(id, owner.Id, OtherMobile, Ct)).Value;
        });
        Target(await SignIn(cms.Client(), OtherMobile, temporary)).ShouldNotStartWith(LoginPath);
    }

    [Fact]
    [Trait("Feature", "F-PLT-12")]
    public async Task Domain_BecomesPrimaryAndTheFirstAddressCanComeBack()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        var (id, _) = await CreateShop(cms, probe);
        await As(cms, probe, Mobile, async services =>
        {
            var management = services.GetRequiredService<TenantManagement>();
            var second = (await management.CreateAsync("Two", "two", Vertical.FabricShop, "Reza", OtherMobile, Ct)).Value.Id;

            (await management.SetPrimaryDomainAsync(id, " HTTPS://Parche.example ", Ct)).IsSuccess.ShouldBe(false);
            (await management.SetPrimaryDomainAsync(id, " Parche.example ", Ct)).Error.ShouldBeNull();
            (await Domains(id)).ShouldBe([new("parche.example", true, true), new("parche.orak.localhost", false, true)], ignoreOrder: true);

            foreach (var taken in new[] { "parche.example", "parche.orak.localhost", "new.orak.localhost", "x y" })
            {
                (await management.SetPrimaryDomainAsync(second, taken, Ct)).IsSuccess.ShouldBeFalse(taken);
            }

            (await Domains(second)).ShouldBe([new("two.orak.localhost", true, true)]);

            (await management.SetPrimaryDomainAsync(id, "parche.orak.localhost", Ct)).Error.ShouldBeNull();
            (await Domains(id)).Single(d => d.IsPrimary).Hostname.ShouldBe("parche.orak.localhost");

            async Task<IReadOnlyList<TenantFileDomain>> Domains(Guid tenant) =>
                (await services.GetRequiredService<PlatformTenantQueries>().GetAsync(tenant, Ct)).Value.Domains;
        });

        (await cms.Query(db => db.Set<AuditLog>().CountAsync(a => a.Action == "TenantDomain.MadePrimary" && a.ActorUserId == cms.SuperAdminId, Ct))).ShouldBe(2);
    }

    [Fact]
    [Trait("Feature", "F-PLT-13")]
    public async Task Health_CountsWhatIsStuckInEachShop()
    {
        var (cms, probe) = await Ready();
        await using var _ = cms;
        var (id, _) = await CreateShop(cms, probe);
        var bakery = await cms.CreateTenant();
        var well = await cms.CreateTenant(vertical: Vertical.GeneralShop);
        await cms.InScope(async services =>
        {
            using var scope = services.GetRequiredService<ITenantContext>().BeginScope(id);
            var db = services.GetRequiredService<OrakDbContext>();
            var outbox = services.GetRequiredService<Outbox>();
            outbox.Add(new SmsMessage("09121112233", "x", "just now"));
            outbox.Add(new SmsMessage("09121112233", "x", "late"));
            outbox.Add(new SmsMessage("09121112233", "x", "failed"));
            await db.SaveChangesAsync(Ct);
            await db.Set<OutboxMessage>().Where(m => m.Body.Contains("late"))
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.CreatedAt, cms.Clock.GetUtcNow().AddHours(-1)), Ct);
            await db.Set<OutboxMessage>().Where(m => m.Body.Contains("failed"))
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, OutboxStatus.Failed), Ct);
        });

        await As(cms, probe, Mobile, async services =>
        {
            var shops = (await services.GetRequiredService<ShopHealthService>().ListAsync(Ct)).Value;
            shops.Select(s => (s.TenantId, s.FailedMessages, s.LateMessages, s.UnclearPayments, s.LastOrderAt))
                .ShouldBe([(id, 1, 1, 0, null), (well, 0, 0, 0, null)]);
            shops.ShouldNotContain(s => s.TenantId == bakery);
        });
        await cms.CreateUser(OtherMobile, Roles.TenantOwner, tenantId: well);
        await As(cms, probe, OtherMobile, async services =>
            (await services.GetRequiredService<ShopHealthService>().ListAsync(Ct)).Error.ShouldNotBeNull().Code.ShouldBe("identity.access.denied"));
    }

    [Fact]
    [Trait("Feature", "F-SHP-31")]
    [Trait("Feature", "F-SHP-35")]
    public async Task OwnerPagesAndFiles_AreClosedForAnEditorAndFilesAreNoted()
    {
        var (cms, _) = await Ready();
        await using var disposal = cms;
        var shop = await cms.CreateTenant(vertical: Vertical.FabricShop);
        await cms.CreateUser(OwnerMobile, Roles.TenantOwner, tenantId: shop);
        await cms.CreateUser(OtherMobile, Roles.TenantEditor, tenantId: shop);
        var (owner, editor) = (cms.Client(), cms.Client());
        await SignIn(owner, OwnerMobile);
        await SignIn(editor, OtherMobile);
        string[] files = [.. typeof(ExportFile).GetFields().Select(f => (string)f.GetRawConstantValue()!)];
        string[] money =
        [
            "/shop/buyers", "/shop/products/prices", "/shop/reports/products", "/shop/reports/places", "/shop/reports/unfinished",
            "/shop/reports/buyers", "/users/activity", .. files.Select(f => $"/shop/export/{f}"),
        ];
        foreach (var path in money)
        {
            (await owner.GetAsync(path, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
            (await editor.GetAsync(path, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            Target(await cms.Client().GetAsync(path, Ct)).ShouldStartWith(LoginPath, customMessage: path);
        }

        foreach (var path in new[] { "/shop/reports/turn", "/shop/reports/speed", "/shop/orders/tracking", "/shop/orders/slips", "/announcement" })
        {
            (await editor.GetAsync(path, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
        }

        (await cms.Query(db => db.Set<AuditLog>().CountAsync(a => a.Action == "Export.Downloaded" && a.TenantId == shop, Ct))).ShouldBe(files.Length);
        (await owner.GetAsync("/shop/export/none", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var file = await owner.GetAsync("/shop/export/orders?queue=0", Ct);
        file.Content.Headers.ContentType!.MediaType.ShouldBe(XlsxWriter.ContentType);
        file.Headers.CacheControl!.ToString().ShouldBe("no-store, private");
    }

    private static async Task<(Guid Id, string Password)> CreateShop(CmsApp cms, SessionProbe probe)
    {
        ProvisionedTenant created = null!;
        await As(cms, probe, Mobile, async services => created = (await services.GetRequiredService<TenantManagement>()
            .CreateAsync("Parche", "parche", Vertical.FabricShop, "Sara", OwnerMobile, Ct)).Value);
        return (created.Id, created.TemporaryPassword);
    }

    private static async Task<OwnerContact> OwnerOf(IServiceProvider services, Guid tenant) =>
        (await services.GetRequiredService<PlatformUserQueries>().ListOwnersAsync(tenant, Ct)).Value.ShouldHaveSingleItem();

    // A temporary password opens nothing else, so the test sets the usual one.
    private static async Task FirstSignIn(CmsApp cms, string mobile, string temporary)
    {
        var id = await cms.Query(db => db.Set<ApplicationUser>().Where(u => u.UserName == mobile).Select(u => u.Id).SingleAsync(Ct));
        await cms.InScope(async services =>
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByIdAsync(id.ToString())).ShouldNotBeNull();
            (await users.ChangePasswordAsync(user, temporary, Password)).Succeeded.ShouldBeTrue();
        });
        await cms.UpdateUser(id, u => u.MustChangePassword, false);
    }

    [Fact]
    [Trait("Feature", "F-PLT-02")]
    public async Task Pages_OpenToTheSuperAdminOnly()
    {
        var (cms, _) = await Ready();
        await using var disposal = cms;
        await cms.CreateUser(OwnerMobile, Roles.TenantOwner);
        var tenant = await cms.CreateTenant();
        string[] paths = ["/platform", "/platform/tenants/new", $"/platform/tenants/{tenant}", "/platform/audit", "/platform/health"];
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
            var id = (await management.CreateAsync("Parche", "parche", Vertical.FabricShop, "Sara", OwnerMobile, Ct)).Value.Id;
            await management.CreateAsync("Other", "other", Vertical.FabricShop, "Reza", OtherMobile, Ct);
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
    private static async Task<HttpStatusCode> SiteStatus(CmsApp cms, string host = "parche.orak.localhost")
    {
        var status = HttpStatusCode.Unused;
        await cms.InScope(async services =>
        {
            await using var site = WebHosts.Host<PublicHost>(
                services.GetRequiredService<IConfiguration>().GetConnectionString("Orak")!);
            status = (await site.CreateClient().GetAsync($"http://{host}/", Ct)).StatusCode;
        });
        return status;
    }
}
