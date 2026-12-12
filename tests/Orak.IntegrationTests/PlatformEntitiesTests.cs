using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-PLT-01")]
public sealed class PlatformEntitiesTests(PlatformEntitiesTests.Database database)
    : IClassFixture<PlatformEntitiesTests.Database>
{
    private const string Limits = "{}";

    private static readonly DateTimeOffset Start = new(2026, 12, 12, 8, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string UniqueSlug() => $"t{Guid.NewGuid():N}";

    private static Tenant NewTenant(string? slug = null) =>
        Tenant.Create("Sweet", slug ?? UniqueSlug(), Vertical.Bakery).Value;

    private static Plan NewPlan(string? code = null, string limits = Limits) =>
        Plan.Create(code ?? Guid.NewGuid().ToString("N"), "Trial", limits);

    private static Subscription NewSubscription(Guid tenantId, Guid planId) => Subscription.StartTrial(
        tenantId, planId, Start, Start.AddDays(1), Start, Start.AddDays(1));

    private async Task Save(params object[] entities)
    {
        await using var session = database.Host.Open();
        using var platform = session.Services.GetRequiredService<IPlatformOperationScope>().Begin();
        session.Db.AddRange(entities);
        await session.Db.SaveChangesAsync(Ct);
    }

    private async Task ShouldViolate(string constraint, params object[] entities)
    {
        var failure = await Should.ThrowAsync<DbUpdateException>(() => Save(entities));
        failure.InnerException.ShouldNotBeNull().Message.ShouldContain(constraint);
    }

    [Fact]
    public async Task Migrate_CreatesThePlatformTables()
    {
        await using var session = database.Host.Open();

        var tables = await session.Db.Database
            .SqlQuery<string>($"SELECT name AS Value FROM sys.tables WHERE schema_id = SCHEMA_ID('platform')")
            .ToListAsync(Ct);

        foreach (var table in new[] { "Tenants", "Plans", "Subscriptions", "AuditLogs" })
        {
            tables.ShouldContain(table);
        }
    }

    [Fact]
    public async Task Save_InPlatformScope_RoundTrips()
    {
        var tenant = NewTenant();
        var plan = NewPlan();
        var subscription = NewSubscription(tenant.Id, plan.Id);

        await Save(tenant, plan, subscription);

        await using var session = database.Host.Open();
        var storedTenant = await session.Db.Set<Tenant>().SingleAsync(t => t.Id == tenant.Id, Ct);
        storedTenant.Slug.ShouldBe(tenant.Slug);
        storedTenant.Vertical.ShouldBe(Vertical.Bakery);
        storedTenant.Status.ShouldBe(TenantStatus.PendingSetup);
        (await session.Db.Set<Plan>().SingleAsync(p => p.Id == plan.Id, Ct)).LimitsJson.ShouldBe(Limits);
        var stored = await session.Db.Set<Subscription>().SingleAsync(s => s.Id == subscription.Id, Ct);
        stored.TenantId.ShouldBe(tenant.Id);
        stored.PlanId.ShouldBe(plan.Id);
        stored.Status.ShouldBe(SubscriptionStatus.Trialing);
        stored.CurrentPeriodEnd.ShouldBe(Start.AddDays(1));
    }

    [Fact]
    public async Task Save_DuplicateSlug_Fails()
    {
        var slug = UniqueSlug();
        await Save(NewTenant(slug));

        await ShouldViolate("IX_Tenants_Slug", NewTenant(slug));
    }

    [Fact]
    public async Task Save_DuplicatePlanCode_Fails()
    {
        var code = Guid.NewGuid().ToString("N");
        await Save(NewPlan(code));

        await ShouldViolate("IX_Plans_Code", NewPlan(code));
    }

    [Fact]
    public async Task Save_SecondSubscriptionOfATenant_Fails()
    {
        var tenant = NewTenant();
        var plan = NewPlan();
        await Save(tenant, plan, NewSubscription(tenant.Id, plan.Id));

        await ShouldViolate("IX_Subscriptions_TenantId", NewSubscription(tenant.Id, plan.Id));
    }

    [Fact]
    public Task Save_LimitsThatAreNotJson_Fails() =>
        ShouldViolate("CK_Plans_LimitsJson", NewPlan(limits: "not json"));

    [Fact]
    public async Task Save_ChangedVertical_Throws()
    {
        var tenant = NewTenant();
        await Save(tenant);

        await using var session = database.Host.Open();
        using var platform = session.Services.GetRequiredService<IPlatformOperationScope>().Begin();
        var stored = await session.Db.Set<Tenant>().SingleAsync(t => t.Id == tenant.Id, Ct);

        await Should.ThrowAsync<InvalidOperationException>(async () =>
        {
            session.Db.Entry(stored).Property(t => t.Vertical).CurrentValue = Vertical.CookingTeacher;
            await session.Db.SaveChangesAsync(Ct);
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Roles.TenantOwner)]
    public async Task Save_WithoutPlatformScopeOrSuperAdmin_IsRefused(string? role)
    {
        await using var session = database.Host.Open(Guid.CreateVersion7());
        database.Host.User.Role = role;
        try
        {
            session.Db.Add(NewTenant());

            await Should.ThrowAsync<TenantIsolationException>(() => session.Db.SaveChangesAsync(Ct));
        }
        finally
        {
            database.Host.User.Role = null;
        }
    }

    public sealed class Database(SqlServerFixture sql) : IAsyncLifetime
    {
        internal TenancyHost Host { get; private set; } = null!;

        public async ValueTask InitializeAsync()
        {
            Host = new TenancyHost(sql.ConnectionString(SqlServerFixture.UniqueName("platform")), includeSamples: false);
            await using var session = Host.Open();
            await session.Db.Database.MigrateAsync();
        }

        public async ValueTask DisposeAsync() => await Host.DisposeAsync();
    }
}
