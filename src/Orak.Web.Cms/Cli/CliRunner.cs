using System.Text;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Identity.Services;
using Orak.Persistence;
using Orak.SharedKernel.Seeding;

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

    private const string Seed = "seed";
    private const string CreateSuperAdmin = "create-superadmin";
    private const string MobileOption = "--mobile";
    private const string NameOption = "--name";

    public static bool IsCliCommand(string[] args) => args is [Seed or CreateSuperAdmin, ..];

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
        var mobile = string.Empty;
        var name = string.Empty;
        var createsSuperAdmin = args is [CreateSuperAdmin, ..];

        if (createsSuperAdmin ? !TryReadOptions(args[1..], out mobile, out name) : args is not [Seed])
        {
            output.WriteLine("Usage:");
            output.WriteLine($"  {Seed}");
            output.WriteLine($"  {CreateSuperAdmin} {MobileOption} <mobile> {NameOption} <display name>");
            output.WriteLine("The password is prompted for, or read as one line from standard input.");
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

            return createsSuperAdmin
                ? await CreateSuperAdminAsync(scope.ServiceProvider, mobile, name, ct)
                : Succeeded;
        }
        catch (Exception exception)
        {
            // The boundary of a command: report, log, and exit non-zero so that logs are still flushed.
            services.GetRequiredService<ILogger<CliRunner>>().LogError(exception, "CLI command {Command} failed", args[0]);
            output.WriteLine($"error: cli.unexpected ({exception.GetType().Name}); details are in the log.");
            return Failed;
        }
    }

    private async Task<int> CreateSuperAdminAsync(IServiceProvider scoped, string mobile, string name, CancellationToken ct)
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
            .CreateAsync(mobile, name, password ?? string.Empty, ct);

        if (!result.IsSuccess)
        {
            output.WriteLine($"error: {result.Error!.Code}");
            return Failed;
        }

        output.WriteLine($"SuperAdmin created: {result.Value}");
        return Succeeded;
    }

    // Exactly the two options, each once, in either order.
    private static bool TryReadOptions(string[] options, out string mobile, out string name)
    {
        (mobile, name) = options switch
        {
            [MobileOption, var m, NameOption, var n] => (m, n),
            [NameOption, var n, MobileOption, var m] => (m, n),
            _ => (string.Empty, string.Empty),
        };

        return options is [MobileOption, _, NameOption, _] or [NameOption, _, MobileOption, _];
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
}
