using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Services;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Seeding;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Cms.Cli;

/// <summary>
/// The operator commands of the CMS executable. Output is English ASCII with stable error codes. A password
/// is never taken from the command line, where it would end up in shell history and process lists.
/// </summary>
/// <param name="services">The host's root provider.</param>
/// <param name="input">Source of the password when <paramref name="promptSecret"/> is null.</param>
/// <param name="output">Where messages for the operator go.</param>
/// <param name="promptSecret">Set on a terminal: shows the label and reads without echo.</param>
internal sealed class CliRunner(
    IServiceProvider services,
    TextReader input,
    TextWriter output,
    Func<string, string?>? promptSecret = null)
{
    public const int Succeeded = 0;
    public const int Failed = 1;
    public const int InvalidUsage = 2;

    private const string MobileOption = "--mobile";
    private const string NameOption = "--name";
    private const string SlugOption = "--slug";
    private const string VerticalOption = "--vertical";
    private const string OwnerNameOption = "--owner-name";
    private const string OwnerMobileOption = "--owner-mobile";
    private const string DomainOption = "--domain";

    // Every option of a command is required.
    private static readonly Dictionary<string, Command> Commands = new(StringComparer.Ordinal)
    {
        ["seed"] = new([], (_, _, _, _) => Task.FromResult(Succeeded)),
        ["create-superadmin"] = new([MobileOption, NameOption], (cli, sp, o, ct) => cli.CreateSuperAdminAsync(sp, o, ct)),
        ["create-tenant"] = new(
            [NameOption, SlugOption, VerticalOption, OwnerNameOption, OwnerMobileOption],
            (cli, sp, o, ct) => cli.CreateTenantAsync(sp, o, ct)),
        ["activate-tenant"] = new([SlugOption], (cli, sp, o, ct) => cli.ActivateTenantAsync(sp, o, ct)),
        ["set-domain"] = new([SlugOption, DomainOption], (cli, sp, o, ct) => cli.SetDomainAsync(sp, o, ct)),
        ["reset-owner-password"] = new([MobileOption], (cli, sp, o, ct) => cli.ResetOwnerPasswordAsync(sp, o, ct)),
        ["reset-superadmin-password"] = new([MobileOption], (cli, sp, o, ct) => cli.ResetSuperAdminPasswordAsync(sp, o, ct)),
    };

    private delegate Task<int> Handler(
        CliRunner cli, IServiceProvider scoped, IReadOnlyDictionary<string, string> options, CancellationToken ct);

    public static bool IsCliCommand(string[] args) => args.Length > 0 && Commands.ContainsKey(args[0]);

    public static async Task<int> RunFromConsoleAsync(IServiceProvider services, string[] args)
    {
        if (!Console.IsInputRedirected)
        {
            return await new CliRunner(services, Console.In, Console.Out, ReadMasked).RunAsync(args, CancellationToken.None);
        }

        // Piped input is read as UTF-8, the encoding a browser will send the same password in.
        using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        return await new CliRunner(services, input, Console.Out).RunAsync(args, CancellationToken.None);
    }

    public async Task<int> RunAsync(string[] args, CancellationToken ct)
    {
        if (args.Length == 0
            || !Commands.TryGetValue(args[0], out var command)
            || ReadOptions(args[1..], command.Options) is not { } options)
        {
            output.WriteLine("Usage:");
            foreach (var (name, known) in Commands)
            {
                output.WriteLine($"  {name}{string.Concat(known.Options.Select(o => $" {o} <{o[2..]}>"))}");
            }

            output.WriteLine($"Verticals: {string.Join(", ", Enum.GetNames<Vertical>())}.");
            output.WriteLine("A SuperAdmin password is prompted for, or read as one line from standard input.");
            return InvalidUsage;
        }

        try
        {
            await using var scope = services.CreateAsyncScope();

            var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();
            if ((await db.Database.GetPendingMigrationsAsync(ct)).Any())
            {
                output.WriteLine("error: cli.database.pending_migrations");
                output.WriteLine("The database is missing or out of date. Apply the migrations, then run this command again.");
                return Failed;
            }

            foreach (var seeder in scope.ServiceProvider.GetServices<IDataSeeder>())
            {
                await seeder.SeedAsync(ct);
            }

            output.WriteLine("Seeding completed.");

            return await command.Run(this, scope.ServiceProvider, options, ct);
        }
        catch (Exception exception)
        {
            // The boundary of a command: report, log, and exit non-zero so that logs are still flushed.
            services.GetRequiredService<ILogger<CliRunner>>().LogError(exception, "CLI command {Command} failed", args[0]);
            output.WriteLine($"error: cli.unexpected ({exception.GetType().Name}); details are in the log.");
            return Failed;
        }
    }

    private async Task<int> CreateSuperAdminAsync(
        IServiceProvider scoped, IReadOnlyDictionary<string, string> options, CancellationToken ct)
    {
        string? password;
        if (promptSecret is null)
        {
            password = await input.ReadLineAsync(ct);
        }
        else
        {
            password = promptSecret("Password: ");
            if (password != promptSecret("Repeat password: "))
            {
                output.WriteLine("error: cli.password.mismatch");
                return Failed;
            }
        }

        var result = await scoped.GetRequiredService<SuperAdminCreator>()
            .CreateAsync(options[MobileOption], options[NameOption], password ?? string.Empty, ct);

        return Report(result, () => output.WriteLine($"SuperAdmin created: {result.Value}"));
    }

    private async Task<int> CreateTenantAsync(
        IServiceProvider scoped, IReadOnlyDictionary<string, string> options, CancellationToken ct)
    {
        // By name only: Enum.TryParse would also take a number.
        var vertical = Enum.GetValues<Vertical>().Cast<Vertical?>().FirstOrDefault(
            v => string.Equals(v.ToString(), options[VerticalOption], StringComparison.OrdinalIgnoreCase));
        if (vertical is null)
        {
            output.WriteLine($"error: cli.vertical.unknown; use one of: {string.Join(", ", Enum.GetNames<Vertical>())}");
            return Failed;
        }

        var result = await scoped.GetRequiredService<ITenantProvisioningService>().ProvisionAsync(
            options[NameOption],
            options[SlugOption],
            vertical.Value,
            options[OwnerNameOption],
            options[OwnerMobileOption],
            ct);

        return Report(result, () =>
        {
            output.WriteLine($"Tenant created: {result.Value.Id}");
            output.WriteLine($"Site: {result.Value.Hostname}");
            WriteTemporaryPassword(scoped, "owner", result.Value.TemporaryPassword);
            output.WriteLine($"Visitors are told that the site is coming soon, until: activate-tenant {SlugOption} <slug>");
        });
    }

    private async Task<int> ActivateTenantAsync(
        IServiceProvider scoped, IReadOnlyDictionary<string, string> options, CancellationToken ct)
    {
        var result = await scoped.GetRequiredService<ITenantAdministration>().ActivateAsync(options[SlugOption], ct);
        return Report(result, () => output.WriteLine("Tenant activated. The site follows within a minute."));
    }

    private async Task<int> SetDomainAsync(
        IServiceProvider scoped, IReadOnlyDictionary<string, string> options, CancellationToken ct)
    {
        var result = await scoped.GetRequiredService<ITenantAdministration>()
            .SetPrimaryDomainAsync(options[SlugOption], options[DomainOption], ct);

        return Report(result, () =>
        {
            output.WriteLine($"Primary domain: {result.Value}");
            output.WriteLine("Its ownership, DNS and certificate were not checked: that is up to you.");
        });
    }

    private async Task<int> ResetOwnerPasswordAsync(
        IServiceProvider scoped, IReadOnlyDictionary<string, string> options, CancellationToken ct)
    {
        var result = await scoped.GetRequiredService<OperatorPasswordReset>().ResetOwnerAsync(options[MobileOption], ct);
        return Report(result, () => WriteTemporaryPassword(scoped, "owner", result.Value));
    }

    private async Task<int> ResetSuperAdminPasswordAsync(
        IServiceProvider scoped, IReadOnlyDictionary<string, string> options, CancellationToken ct)
    {
        var result = await scoped.GetRequiredService<OperatorPasswordReset>().ResetSuperAdminAsync(options[MobileOption], ct);
        return Report(result, () => WriteTemporaryPassword(scoped, "SuperAdmin", result.Value));
    }

    private void WriteTemporaryPassword(IServiceProvider scoped, string whose, string password)
    {
        output.WriteLine($"Temporary password of the {whose}, shown only this once: {password}");
        output.WriteLine($"Login: https://{scoped.GetRequiredService<IOptions<PlatformOptions>>().Value.CmsHost}");
    }

    private int Report(Result result, Action onSuccess)
    {
        if (!result.IsSuccess)
        {
            output.WriteLine($"error: {result.Error!.Code}");
            return Failed;
        }

        onSuccess();
        return Succeeded;
    }

    // Exactly the known options, each once, in any order.
    private static Dictionary<string, string>? ReadOptions(string[] args, string[] known)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in args.Chunk(2))
        {
            if (pair is not [var option, var value] || !known.Contains(option) || !options.TryAdd(option, value))
            {
                return null;
            }
        }

        return options.Count == known.Length ? options : null;
    }

    private static string ReadMasked(string label)
    {
        Console.Write(label);
        var secret = new StringBuilder();

        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return secret.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (secret.Length > 0)
                {
                    secret.Length--;
                    Console.Write("\b \b");
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                secret.Append(key.KeyChar);
                Console.Write('*');
            }
        }
    }

    private sealed record Command(string[] Options, Handler Run);
}
