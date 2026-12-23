using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-FND-03")]
public sealed class MigrationTests(SqlServerFixture sql)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // The production model: module assemblies only, without the sample entities.
    private static ServiceProvider Production(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Orak"] = connectionString })
            .Build());
        services.AddOrakPersistence([.. TenancyHost.ModelAssemblies.SkipLast(1)]);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Migrate_DatabaseFromCreationScript_AppliesSchemaAndDatabaseSettings()
    {
        var database = SqlServerFixture.UniqueName("migrate");
        var script = await File.ReadAllTextAsync(
            Path.Combine(RepositoryRoot(), "deploy", "sql", "create-database.sql"), Ct);
        await sql.ExecuteAsync(script.Replace("OrakWeb", database, StringComparison.Ordinal));
        // The migration must also repair a database that was created without snapshot reads.
        await sql.ExecuteAsync($"ALTER DATABASE [{database}] SET READ_COMMITTED_SNAPSHOT OFF");

        await using var services = Production(sql.ConnectionString(database));
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();

        await db.Database.MigrateAsync(Ct);

        (await db.Database.GetPendingMigrationsAsync(Ct)).ShouldBeEmpty();
        db.Database.HasPendingModelChanges().ShouldBeFalse();
        (await sql.ScalarAsync(
            "SELECT COUNT(*) FROM sys.schemas WHERE name IN ('platform','identity','content','media','forms','bakery','cooking')",
            database)).ShouldBe(7);
        (await sql.ScalarAsync("SELECT CAST(DATABASEPROPERTYEX(DB_NAME(), 'Collation') AS nvarchar(128))", database))
            .ShouldBe("Latin1_General_100_CI_AS_SC_UTF8");
        (await sql.ScalarAsync("SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = DB_NAME()", database))
            .ShouldBe(true);
    }

    [Fact]
    [Trait("Feature", "F-SHP-08")]
    public async Task PaymentSchedule_PutsTheOpenPaymentsOnTheList()
    {
        await using var host = new TenancyHost(sql.ConnectionString(SqlServerFixture.UniqueName("schedule")), includeSamples: false);
        Guid tenant;
        await using (var session = host.Open())
        {
            await session.Db.Database.MigrateAsync(Ct);
            using var platform = session.Services.GetRequiredService<IPlatformOperationScope>().Begin();
            var shop = Tenant.Create("Shop", "shop", Vertical.Shop).Value;
            session.Db.Add(shop);
            await session.Db.SaveChangesAsync(Ct);
            tenant = shop.Id;
        }

        await using var own = host.Open(tenant);
        var db = own.Db;
        T Make<T>()
            where T : class => (T)TenantEntityFactory.Add(db, db.Model.FindEntityType(typeof(T))!);
        var (open, paid) = (Make<OrderPayment>(), Make<OrderPayment>());
        db.Entry(paid).Property(p => p.Status).CurrentValue = OrderPaymentStatus.Succeeded;
        Make<BuyerSession>();
        foreach (var order in db.ChangeTracker.Entries<Order>())
        {
            order.Property(o => o.CheckoutId).CurrentValue = Guid.CreateVersion7();
        }

        await db.SaveChangesAsync(Ct);

        // Back and forward again, because only the schema of today can be written to.
        await db.GetService<IMigrator>().MigrateAsync("20261223050550_BuyerAccounts", Ct);
        await db.Database.MigrateAsync(Ct);

        db.ChangeTracker.Clear();
        var payments = await db.Set<OrderPayment>().AsNoTracking().ToDictionaryAsync(p => p.Id, Ct);
        payments[open.Id].NextCheckAt.ShouldBe(payments[open.Id].CreatedAt);
        payments[paid.Id].NextCheckAt.ShouldBeNull();
        (await db.Set<BuyerSession>().AsNoTracking().SingleAsync(Ct)).IsByShownCode.ShouldBeTrue();
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "OrakWebPlatform.sln")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }

    [Fact]
    public async Task DataProtectionKeys_ArePersisted_AndSharedBetweenApps()
    {
        var connectionString = sql.ConnectionString(SqlServerFixture.UniqueName("keys"));
        await using var cms = Production(connectionString);
        await using (var scope = cms.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Database.MigrateAsync(Ct);
        }

        var token = cms.GetRequiredService<IDataProtectionProvider>().CreateProtector("preview").Protect("payload");

        await using var publicApp = Production(connectionString);
        publicApp.GetRequiredService<IDataProtectionProvider>().CreateProtector("preview").Unprotect(token)
            .ShouldBe("payload");
        await using var read = publicApp.CreateAsyncScope();
        (await read.ServiceProvider.GetRequiredService<OrakDbContext>().DataProtectionKeys.CountAsync(Ct))
            .ShouldBeGreaterThan(0);
    }
}
