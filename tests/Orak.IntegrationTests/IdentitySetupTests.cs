using System.Buffers.Binary;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Seeding;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Cli;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-IDN-01")]
public sealed class IdentitySetupTests(SqlServerFixture sql)
{
    private const string Mobile = "09121234567";
    private const string Password = "vlqzkhtwpm";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // The production model and the Identity module, as a host composes them.
    private ServiceProvider Compose(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Orak"] = sql.ConnectionString(SqlServerFixture.UniqueName("identity")),
            })
            .Build());
        services.AddOrakPersistence([.. TenancyHost.ModelAssemblies.SkipLast(1)]);
        services.AddPlatformModule();
        services.AddIdentityModule();
        configure?.Invoke(services);
        return services.BuildServiceProvider(validateScopes: true);
    }

    private static async Task<T> InScope<T>(ServiceProvider services, Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    private static Task<bool> Migrate(ServiceProvider services) => InScope(services, async s =>
    {
        await s.GetRequiredService<OrakDbContext>().Database.MigrateAsync(Ct);
        return true;
    });

    private static Task<bool> Seed(ServiceProvider services) => InScope(services, async s =>
    {
        foreach (var seeder in s.GetServices<IDataSeeder>())
        {
            await seeder.SeedAsync(Ct);
        }

        return true;
    });

    private async Task<ServiceProvider> Ready()
    {
        var services = Compose();
        await Migrate(services);
        await Seed(services);
        return services;
    }

    private static Task<SharedKernel.Results.Result<Guid>> Create(
        ServiceProvider services,
        string mobile = Mobile,
        string password = Password,
        string name = "Sara Ahmadi") =>
        InScope(services, s => s.GetRequiredService<SuperAdminCreator>().CreateAsync(mobile, name, password, Ct));

    private static Task<int> UserCount(ServiceProvider services) =>
        InScope(services, s => s.GetRequiredService<OrakDbContext>().Set<ApplicationUser>().CountAsync(Ct));

    private static Task<List<AuditLog>> AuditEntries(ServiceProvider services) =>
        InScope(services, s => s.GetRequiredService<OrakDbContext>().Set<AuditLog>().AsNoTracking().ToListAsync(Ct));

    [Fact]
    [Trait("Feature", "F-PLT-01")]
    public async Task Create_Success_WritesOneAuditEntryWithoutPersonalData()
    {
        await using var services = await Ready();

        var id = (await Create(services)).Value;

        var entry = (await AuditEntries(services)).ShouldHaveSingleItem();
        entry.Action.ShouldBe("User.Created");
        entry.EntityType.ShouldBe(nameof(ApplicationUser));
        entry.EntityId.ShouldBe(id);
        entry.TenantId.ShouldBeNull();
        entry.ActorUserId.ShouldBeNull();
        entry.DetailsJson.ShouldBe("""{"role":"SuperAdmin"}""");
    }

    [Fact]
    [Trait("Feature", "F-PLT-01")]
    public async Task Create_InvalidOrDuplicate_WritesNoFurtherAuditEntry()
    {
        await using var services = await Ready();

        (await Create(services, password: "1234567890")).IsSuccess.ShouldBeFalse();
        (await AuditEntries(services)).ShouldBeEmpty();

        (await Create(services)).IsSuccess.ShouldBeTrue();
        (await Create(services)).IsSuccess.ShouldBeFalse();
        (await AuditEntries(services)).ShouldHaveSingleItem();
    }

    [Fact]
    [Trait("Feature", "F-PLT-01")]
    public async Task Create_AuditFails_LeavesNoUser()
    {
        await using var services = Compose(s => s.AddScoped<IAuditService, FailingAuditService>());
        await Migrate(services);
        await Seed(services);

        await Should.ThrowAsync<NotSupportedException>(() => Create(services));

        (await UserCount(services)).ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-PLT-01")]
    public async Task Create_AuditRowRejectedByTheDatabase_LeavesNoUser()
    {
        await using var services = Compose(s => s.AddScoped<IAuditService, UnsavableAuditService>());
        await Migrate(services);
        await Seed(services);

        var failure = await Should.ThrowAsync<DbUpdateException>(() => Create(services));

        failure.InnerException.ShouldNotBeNull().Message.ShouldContain("CK_AuditLogs_DetailsJson");
        (await UserCount(services)).ShouldBe(0);
    }

    [Fact]
    public async Task Create_InternationalMobile_PersistsNormalizedPlatformUser()
    {
        await using var services = await Ready();

        var result = await Create(services, "+98 912 123 4567");

        result.IsSuccess.ShouldBeTrue();
        await InScope(services, async s =>
        {
            var users = s.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByIdAsync(result.Value.ToString()))!;
            user.UserName.ShouldBe(Mobile);
            user.TenantId.ShouldBeNull();
            user.DisplayName.ShouldBe("Sara Ahmadi");
            user.IsActive.ShouldBeTrue();
            user.LastLoginAt.ShouldBeNull();
            user.CreatedAt.ShouldNotBe(default);
            user.PasswordHash.ShouldNotBeNull().ShouldNotContain(Password);
            (await users.CheckPasswordAsync(user, Password)).ShouldBeTrue();

            // Identity's v3 header: format marker, then the PRF (2 is HMAC-SHA512) and the iteration count.
            var hash = Convert.FromBase64String(user.PasswordHash!);
            hash[0].ShouldBe((byte)0x01);
            BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(1)).ShouldBe(2u);
            BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(5)).ShouldBe(220_000u);
            return true;
        });
    }

    [Fact]
    public async Task Migrate_CreatesIdentityTables_AndLockoutEndRoundTrips()
    {
        await using var services = await Ready();
        var id = (await Create(services)).Value;
        var until = new DateTimeOffset(2027, 1, 2, 3, 4, 5, TimeSpan.FromHours(3.5));

        await InScope(services, async s =>
        {
            var db = s.GetRequiredService<OrakDbContext>();
            var tables = await db.Database
                .SqlQuery<string>($"SELECT name AS Value FROM sys.tables WHERE schema_id = SCHEMA_ID('identity')")
                .ToListAsync(Ct);
            tables.Order().ShouldBe(
                new[] { "RoleClaims", "Roles", "UserClaims", "UserLogins", "UserRoles", "Users", "UserTokens" }.Order());

            var users = s.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByIdAsync(id.ToString()))!;
            (await users.SetLockoutEndDateAsync(user, until)).Succeeded.ShouldBeTrue();
            return true;
        });

        await InScope(services, async s =>
        {
            var user = await s.GetRequiredService<OrakDbContext>().Set<ApplicationUser>().SingleAsync(Ct);
            user.LockoutEnd.ShouldBe(until);
            user.UpdatedAt.ShouldNotBeNull();
            return true;
        });
    }

    [Fact]
    public async Task Seed_Twice_LeavesExactlyThreeRoles()
    {
        await using var services = await Ready();

        await Seed(services);

        var roles = await InScope(services, s => s.GetRequiredService<OrakDbContext>().Set<ApplicationRole>()
            .Select(r => r.Name!)
            .ToListAsync(Ct));
        roles.Order().ShouldBe(new[] { Roles.SuperAdmin, Roles.TenantEditor, Roles.TenantOwner }.Order());
    }

    [Fact]
    public async Task Create_NewMobile_AssignsSuperAdminRole()
    {
        await using var services = await Ready();

        var id = (await Create(services)).Value;

        var roles = await InScope(services, async s =>
        {
            var users = s.GetRequiredService<UserManager<ApplicationUser>>();
            return await users.GetRolesAsync((await users.FindByIdAsync(id.ToString()))!);
        });
        roles.ShouldBe([Roles.SuperAdmin]);
    }

    [Fact]
    public async Task Create_RoleAssignmentFails_LeavesNoUser()
    {
        await using var services = Compose();
        await Migrate(services);

        // Without seeded roles the account is inserted and the role assignment then fails.
        await Should.ThrowAsync<InvalidOperationException>(() => Create(services));

        (await UserCount(services)).ShouldBe(0);
    }

    [Theory]
    [InlineData("12345", Password, "Sara", "identity.user.mobile_invalid")]
    [InlineData(Mobile, Password, "  ", "identity.user.name_required")]
    [InlineData(Mobile, "vlqzkhtwp", "Sara", "identity.password.too_short")]
    [InlineData(Mobile, "1234567890", "Sara", "identity.password.too_common")]
    [InlineData(Mobile, Mobile, "Sara", "identity.password.matches_identity")]
    public async Task Create_InvalidInput_ReturnsCodeAndLeavesNoUser(
        string mobile,
        string password,
        string name,
        string code)
    {
        await using var services = await Ready();

        var result = await Create(services, mobile, password, name);

        result.Error.ShouldNotBeNull().Code.ShouldBe(code);
        (await UserCount(services)).ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-IDN-02")]
    public async Task Create_PasswordOverTheCap_ReturnsCodeAndLeavesNoUser()
    {
        await using var services = await Ready();

        var result = await Create(services, Mobile, new string('v', 129), "Sara");

        result.Error.ShouldNotBeNull().Code.ShouldBe("identity.password.too_long");
        (await UserCount(services)).ShouldBe(0);
    }

    [Theory]
    [InlineData(Mobile)]
    [InlineData("+989121234567")]
    [InlineData("00989121234567")]
    [InlineData("persian")]
    public async Task Create_ExistingMobile_IsRejected(string spelling)
    {
        await using var services = await Ready();
        (await Create(services)).IsSuccess.ShouldBeTrue();

        var second = await Create(services, spelling == "persian" ? FaDigits.ToPersian(Mobile) : spelling);

        second.Error.ShouldNotBeNull().Code.ShouldBe("identity.user.mobile_taken");
        (await UserCount(services)).ShouldBe(1);
    }

    [Fact]
    public async Task Insert_SameMobileForAnotherTenant_ViolatesUniqueIndex()
    {
        await using var services = await Ready();
        await Create(services);

        var failure = await Should.ThrowAsync<DbUpdateException>(() => InScope(services, async s =>
        {
            var db = s.GetRequiredService<OrakDbContext>();
            var user = (ApplicationUser)Activator.CreateInstance(typeof(ApplicationUser), nonPublic: true)!;
            user.UserName = user.NormalizedUserName = Mobile;
            var entry = db.Add(user);
            entry.Property(u => u.TenantId).CurrentValue = Guid.CreateVersion7();
            entry.Property(u => u.DisplayName).CurrentValue = "Other";
            return await db.SaveChangesAsync(Ct);
        }));

        failure.InnerException.ShouldNotBeNull().Message.ShouldContain("UserNameIndex");
    }

    [Fact]
    public async Task Create_ConcurrentSameMobile_LeavesOneAccount()
    {
        await using var services = await Ready();

        var attempts = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(
            async () =>
            {
                try
                {
                    return (await Create(services)).IsSuccess;
                }
                catch (DbUpdateException)
                {
                    // A lost race surfaces as the unique index violation rather than as mobile_taken.
                    return false;
                }
            },
            Ct)));

        attempts.Count(succeeded => succeeded).ShouldBe(1);
        (await UserCount(services)).ShouldBe(1);
    }

    [Fact]
    public async Task SetUserName_NonCanonicalMobile_IsRejectedByTheUserManager()
    {
        await using var services = await Ready();
        var id = (await Create(services)).Value;

        var result = await InScope(services, async s =>
        {
            var users = s.GetRequiredService<UserManager<ApplicationUser>>();
            return await users.SetUserNameAsync((await users.FindByIdAsync(id.ToString()))!, "+989351112233");
        });

        result.Errors.Select(e => e.Code).ShouldBe(["identity.user.mobile_invalid"]);
    }

    [Fact]
    public async Task PasswordOptions_AreApplied()
    {
        await using var services = Compose();

        services.GetRequiredService<IOptions<PasswordHasherOptions>>().Value.IterationCount.ShouldBe(220_000);
        services.GetRequiredService<IOptions<IdentityOptions>>().Value.Password.RequiredLength.ShouldBe(10);
    }

    private static async Task<(int Exit, string Output)> Cli(
        ServiceProvider services,
        string? standardInput,
        params string[] args)
    {
        using var input = new StringReader(standardInput ?? string.Empty);
        using var output = new StringWriter();
        var exit = await new CliRunner(services, input, output).RunAsync(args, Ct);
        return (exit, output.ToString());
    }

    private static string[] CreateArguments(string mobile = Mobile) =>
        ["create-superadmin", "--mobile", mobile, "--name", "Sara Ahmadi"];

    [Fact]
    public async Task Cli_CreateSuperAdmin_SeedsCreatesAndNeverPrintsThePassword()
    {
        await using var services = Compose();
        await Migrate(services);

        var created = await Cli(services, Password + "\n", CreateArguments());
        var duplicate = await Cli(services, Password + "\n", CreateArguments());
        var weak = await Cli(services, "1234567890\n", CreateArguments("09351112233"));
        var missing = await Cli(services, null, CreateArguments("09351112233"));

        created.Exit.ShouldBe(CliRunner.Succeeded);
        created.Output.ShouldContain("SuperAdmin created");
        duplicate.Exit.ShouldBe(CliRunner.Failed);
        duplicate.Output.ShouldContain("identity.user.mobile_taken");
        weak.Exit.ShouldBe(CliRunner.Failed);
        weak.Output.ShouldContain("identity.password.too_common");
        missing.Exit.ShouldBe(CliRunner.Failed);
        missing.Output.ShouldContain("identity.password.too_short");
        foreach (var output in new[] { created.Output, duplicate.Output, weak.Output })
        {
            output.ShouldNotContain(Password);
            output.ShouldNotContain("1234567890");
        }

        (await UserCount(services)).ShouldBe(1);
    }

    [Fact]
    public async Task Cli_SeedTwice_SucceedsAndLeavesExactlyThreeRoles()
    {
        await using var services = Compose();
        await Migrate(services);

        var first = await Cli(services, null, "seed");
        var second = await Cli(services, null, "seed");

        first.Exit.ShouldBe(CliRunner.Succeeded);
        second.Exit.ShouldBe(CliRunner.Succeeded);
        var roles = await InScope(services, s => s.GetRequiredService<OrakDbContext>().Set<ApplicationRole>()
            .CountAsync(Ct));
        roles.ShouldBe(3);
        (await UserCount(services)).ShouldBe(0);
    }

    [Fact]
    public async Task Cli_PromptedPasswordsMatch_CreatesTheAccount()
    {
        await using var services = await Ready();
        using var output = new StringWriter();

        var exit = await new CliRunner(services, TextReader.Null, output, _ => Password)
            .RunAsync(CreateArguments(), Ct);

        exit.ShouldBe(CliRunner.Succeeded);
        output.ToString().ShouldNotContain(Password);
        (await UserCount(services)).ShouldBe(1);
    }

    [Fact]
    public async Task Cli_PromptedPasswordsDiffer_Fails()
    {
        await using var services = await Ready();
        var answers = new Queue<string>([Password, Password + "x"]);
        using var output = new StringWriter();

        var exit = await new CliRunner(services, TextReader.Null, output, _ => answers.Dequeue())
            .RunAsync(CreateArguments(), Ct);

        exit.ShouldBe(CliRunner.Failed);
        output.ToString().ShouldContain("cli.password.mismatch");
        (await UserCount(services)).ShouldBe(0);
    }

    [Fact]
    public async Task Cli_PendingMigrations_FailsWithoutWriting()
    {
        await using var services = Compose();

        var result = await Cli(services, null, "seed");

        result.Exit.ShouldBe(CliRunner.Failed);
        result.Output.ShouldContain("cli.database.pending_migrations");
    }

    [Theory]
    [InlineData("seed", "--force")]
    [InlineData("create-superadmin")]
    [InlineData("create-superadmin", "--mobile", Mobile)]
    [InlineData("create-superadmin", "--mobile", Mobile, "--name", "Sara", "--password", Password)]
    public async Task Cli_WrongArguments_PrintUsageWithoutEchoingThem(params string[] args)
    {
        await using var services = Compose();

        var result = await Cli(services, null, args);

        result.Exit.ShouldBe(CliRunner.InvalidUsage);
        result.Output.ShouldContain("Usage:");
        result.Output.ShouldNotContain(Password);
    }

    private sealed class FailingAuditService : IAuditService
    {
        public void Record(AuditEntry entry) => throw new NotSupportedException();
    }

    // Stages successfully and fails only when the caller saves.
    private sealed class UnsavableAuditService(OrakDbContext db, TimeProvider clock) : IAuditService
    {
        public void Record(AuditEntry entry) => db.Add(AuditLog.Create(
            null, null, entry.Action, entry.EntityType, entry.EntityId, "not json", clock.GetUtcNow()));
    }
}
