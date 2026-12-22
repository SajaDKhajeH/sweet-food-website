using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>
/// The release gate of MULTITENANCY.md §7. It runs for every <see cref="ITenantOwned"/> entity of the
/// model, so new entities are covered without writing a test.
/// </summary>
[Trait("Feature", "F-FND-05")]
public sealed class TenantIsolationTests(TenantIsolationTests.Database database)
    : IClassFixture<TenantIsolationTests.Database>
{
    public static TheoryData<string> TenantOwnedEntities() => EntitiesMarked<ITenantOwned>();

    public static TheoryData<string> AppendOnlyEntities() => EntitiesMarked<IAppendOnly>();

    private static TheoryData<string> EntitiesMarked<TMarker>()
    {
        using var host = new TenancyHost("Server=unused");
        var session = host.Open();
        return [.. session.Db.Model.GetEntityTypes()
            .Where(e => typeof(TMarker).IsAssignableFrom(e.ClrType))
            .Select(e => e.Name)];
    }

    [Fact]
    public void Suite_IsNotVacuous() => TenantOwnedEntities().Count.ShouldBeGreaterThanOrEqualTo(2);

    [Theory]
    [MemberData(nameof(TenantOwnedEntities))]
    public async Task Queries_ReturnOnlyTheCurrentTenant(string entityName)
    {
        var (a, idA) = await SeedAsync(entityName);
        var (_, idB) = await SeedAsync(entityName);

        await using var session = database.Host.Open(a);
        var visible = await LoadAsync(session.Db, entityName);

        visible.Select(Id).ShouldContain(idA);
        visible.Select(Id).ShouldNotContain(idB);
    }

    [Theory]
    [MemberData(nameof(TenantOwnedEntities))]
    public async Task Queries_WithoutTenant_ReturnNothing(string entityName)
    {
        await SeedAsync(entityName);

        await using var session = database.Host.Open();

        (await LoadAsync(session.Db, entityName)).ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(TenantOwnedEntities))]
    public async Task UpdateAndDelete_OfForeignRow_Fail(string entityName)
    {
        var (b, idB) = await SeedAsync(entityName);
        var foreign = await LoadOneAsync(b, entityName, idB);

        foreach (var state in new[] { EntityState.Modified, EntityState.Deleted })
        {
            await using var session = database.Host.Open(Guid.CreateVersion7());
            session.Db.Entry(foreign).State = state;

            await Should.ThrowAsync<TenantIsolationException>(
                () => session.Db.SaveChangesAsync(TestContext.Current.CancellationToken));
        }
    }

    [Theory]
    [MemberData(nameof(TenantOwnedEntities))]
    public async Task UpdateAndDelete_WithForgedTenantId_AffectNothing(string entityName)
    {
        var (b, idB) = await SeedAsync(entityName);
        var attacker = Guid.CreateVersion7();

        foreach (var state in new[] { EntityState.Modified, EntityState.Deleted })
        {
            var stub = await LoadOneAsync(b, entityName, idB);
            await using var session = database.Host.Open(attacker);

            // The stub claims to belong to the attacker; the database row does not.
            var entry = session.Db.Entry(stub);
            entry.State = EntityState.Detached;
            stub.GetType().GetProperty(nameof(ITenantOwned.TenantId))!.SetValue(stub, attacker);
            session.Db.Entry(stub).State = state;

            await Should.ThrowAsync<DbUpdateConcurrencyException>(
                () => session.Db.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        (await LoadOneAsync(b, entityName, idB)).ShouldNotBeNull();
    }

    [Theory]
    [MemberData(nameof(TenantOwnedEntities))]
    public async Task Insert_ForAnotherTenant_Fails(string entityName)
    {
        await using var session = database.Host.Open(Guid.CreateVersion7());
        var entity = TenantEntityFactory.Add(session.Db, session.Db.Model.FindEntityType(entityName)!);
        session.Db.Entry(entity).Property(nameof(ITenantOwned.TenantId)).CurrentValue = Guid.CreateVersion7();

        await Should.ThrowAsync<TenantIsolationException>(
            () => session.Db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [MemberData(nameof(TenantOwnedEntities))]
    public async Task Insert_WithoutTenant_Fails(string entityName)
    {
        await using var session = database.Host.Open();
        TenantEntityFactory.Add(session.Db, session.Db.Model.FindEntityType(entityName)!);

        await Should.ThrowAsync<TenantIsolationException>(
            () => session.Db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Feature", "F-PLT-01")]
    public void AppendOnlySuite_IsNotVacuous() => AppendOnlyEntities().Count.ShouldBeGreaterThanOrEqualTo(1);

    [Theory]
    [Trait("Feature", "F-PLT-01")]
    [MemberData(nameof(AppendOnlyEntities))]
    public async Task AppendOnly_CanBeInsertedByAnyoneAndNeverChanged(string entityName)
    {
        // No tenant, no role, no platform scope.
        object id;
        await using (var session = database.Host.Open())
        {
            var entity = TenantEntityFactory.Add(session.Db, session.Db.Model.FindEntityType(entityName)!);
            await session.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
            id = Id(entity);
        }

        foreach (var state in new[] { EntityState.Modified, EntityState.Deleted })
        {
            await using var session = database.Host.Open();
            using var platform = session.Services.GetRequiredService<IPlatformOperationScope>().Begin();
            database.Host.User.Role = Roles.SuperAdmin;
            try
            {
                var stored = (await LoadAsync(session.Db, entityName)).Single(e => Id(e).Equals(id));
                session.Db.Entry(stored).State = state;

                var failure = await Should.ThrowAsync<InvalidOperationException>(
                    () => session.Db.SaveChangesAsync(TestContext.Current.CancellationToken));
                failure.Message.ShouldContain("append-only");
            }
            finally
            {
                database.Host.User.Role = null;
            }
        }

        await using var verification = database.Host.Open();
        var unchanged = (await LoadAsync(verification.Db, entityName)).Single(e => Id(e).Equals(id));
        verification.Db.Entry(unchanged).Property("UpdatedAt").CurrentValue.ShouldBeNull();
    }

    private static object Id(object entity) => entity.GetType().GetProperty("Id")!.GetValue(entity)!;

    private static Task<List<object>> LoadAsync(OrakDbContext db, string entityName)
    {
        var type = db.Model.FindEntityType(entityName)!.ClrType;
        var query = (IQueryable<object>)typeof(DbContext).GetMethod(nameof(DbContext.Set), Type.EmptyTypes)!
            .MakeGenericMethod(type)
            .Invoke(db, null)!;
        return query.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<object> LoadOneAsync(Guid tenantId, string entityName, object id)
    {
        await using var session = database.Host.Open(tenantId);
        return (await LoadAsync(session.Db, entityName)).Single(e => Id(e).Equals(id));
    }

    private async Task<(Guid Tenant, object Id)> SeedAsync(string entityName)
    {
        var tenant = Guid.CreateVersion7();
        await using var session = database.Host.Open(tenant);
        var entity = TenantEntityFactory.Add(session.Db, session.Db.Model.FindEntityType(entityName)!);
        await session.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (tenant, Id(entity));
    }

    public sealed class Database(SqlServerFixture sql) : IAsyncLifetime
    {
        internal TenancyHost Host { get; private set; } = null!;

        public async ValueTask InitializeAsync()
        {
            Host = new TenancyHost(sql.ConnectionString(SqlServerFixture.UniqueName("isolation")));
            await using var session = Host.Open();
            await session.Db.Database.EnsureCreatedAsync();
        }

        public async ValueTask DisposeAsync() => await Host.DisposeAsync();
    }
}
