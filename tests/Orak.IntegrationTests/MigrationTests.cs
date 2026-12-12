using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Persistence;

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
