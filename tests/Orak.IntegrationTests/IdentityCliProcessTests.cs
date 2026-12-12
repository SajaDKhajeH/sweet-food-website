using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.Web.Cms;

namespace Orak.IntegrationTests;

/// <summary>The operator commands as an operator runs them: the CMS executable in its own process.</summary>
[Trait("Feature", "F-IDN-01")]
public sealed class IdentityCliProcessTests(SqlServerFixture sql)
{
    private const string Mobile = "09121234567";

    // Ten Persian letters as escapes: shows that piped input is decoded as UTF-8.
    private const string Password = "\u0686\u0631\u0627\u063a\u062f\u0631\u062e\u062a\u0627\u0646";

    private static readonly string[] CreateArguments =
        ["create-superadmin", "--mobile", Mobile, "--name", "Sara Ahmadi"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(int Exit, string Output, string Log)> RunCms(
        string connectionString,
        string? standardInput,
        params string[] args)
    {
        var directory = Directory.CreateTempSubdirectory("orak-test-").FullName;
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = directory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
        };
        start.ArgumentList.Add(typeof(CmsHost).Assembly.Location);
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        start.Environment["DOTNET_ENVIRONMENT"] = "Production";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["ConnectionStrings__Orak"] = connectionString;
        start.Environment["Logging__FilePath"] = Path.Combine(directory, "log-.json");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            if (standardInput is not null)
            {
                await process.StandardInput.WriteLineAsync(standardInput.AsMemory(), timeout.Token);
            }

            process.StandardInput.Close();
            await process.WaitForExitAsync(timeout.Token);

            var log = string.Concat(Directory.GetFiles(directory, "log-*.json").Select(File.ReadAllText));
            return (process.ExitCode, await output + await error, log);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }

    [Fact]
    [Trait("Feature", "F-PLT-01")]
    public async Task CmsProcess_CreateSuperAdmin_CreatesOnceAndExitsNonZeroAfterwards()
    {
        var connectionString = sql.ConnectionString(SqlServerFixture.UniqueName("process"));
        await using var cms = new WebApplicationFactory<CmsHost>()
            .WithWebHostBuilder(builder =>
            {
                var root = Directory.CreateTempSubdirectory("orak-test-").FullName;
                builder.UseEnvironment("Development");
                builder.UseSetting("PlatformDomain", "orak.localhost");
                builder.UseSetting("CmsHost", "cms.orak.localhost");
                builder.UseSetting("ConnectionStrings:Orak", connectionString);
                builder.UseSetting("Storage:Root", root);
                builder.UseSetting("Logging:FilePath", Path.Combine(root, "log-.json"));
            });
        await using (var scope = cms.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Database.MigrateAsync(Ct);
        }

        var created = await RunCms(connectionString, Password, CreateArguments);
        var duplicate = await RunCms(connectionString, Password, CreateArguments);

        created.Exit.ShouldBe(0, created.Output);
        created.Output.ShouldContain("SuperAdmin created");
        duplicate.Exit.ShouldBe(1, duplicate.Output);
        duplicate.Output.ShouldContain("identity.user.mobile_taken");
        foreach (var text in new[] { created.Output, created.Log, duplicate.Output, duplicate.Log })
        {
            text.ShouldNotContain(Password);
            text.ShouldNotContain(Mobile);
        }

        // The CMS host composes the Identity module, so it verifies what its own command stored.
        await using var verification = cms.Services.CreateAsyncScope();
        var users = verification.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByNameAsync(Mobile)).ShouldNotBeNull();
        (await users.CheckPasswordAsync(user, Password)).ShouldBeTrue();
        (await users.GetRolesAsync(user)).ShouldBe([Roles.SuperAdmin]);

        // Both runs together leave one entry. A command has no signed-in actor and no tenant.
        var audit = (await verification.ServiceProvider.GetRequiredService<OrakDbContext>().Set<AuditLog>()
            .Where(a => a.Action == "User.Created")
            .ToListAsync(Ct)).ShouldHaveSingleItem();
        audit.EntityId.ShouldBe(user.Id);
        audit.ActorUserId.ShouldBeNull();
        audit.TenantId.ShouldBeNull();
        audit.DetailsJson.ShouldNotContain(Mobile);
        audit.DetailsJson.ShouldNotContain("Sara");
    }

    [Fact]
    public async Task CmsProcess_PasswordAsArgument_ExitsWithUsageError()
    {
        var result = await RunCms(
            sql.ConnectionString(SqlServerFixture.UniqueName("usage")),
            null,
            [.. CreateArguments, "--password", "vlqzkhtwpm"]);

        result.Exit.ShouldBe(2, result.Output);
        result.Output.ShouldNotContain("vlqzkhtwpm");
    }

    [Theory]
    [InlineData("")]
    [InlineData("Server=127.0.0.1,1;User Id=x;Password=x;Connect Timeout=1;TrustServerCertificate=true")]
    public async Task CmsProcess_UnusableDatabase_ExitsNonZero(string connectionString)
    {
        var result = await RunCms(connectionString, Password, CreateArguments);

        result.Exit.ShouldNotBe(0, result.Output);
        result.Output.ShouldNotContain("SuperAdmin created");
    }
}
