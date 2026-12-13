using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>
/// Runs an action once, immediately before the first command that matches: a write by someone else at that exact
/// point of a request. It is awaited, so the request's thread is never blocked.
/// </summary>
internal sealed class BeforeCommand : DbCommandInterceptor
{
    private Func<string, bool>? _matches;
    private Func<Task>? _action;

    public int Hits { get; private set; }

    public void Arm(Func<string, bool> matches, Func<Task> action)
    {
        _matches = matches;
        _action = action;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await RunAsync(command);
        return result;
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await RunAsync(command);
        return result;
    }

    private async Task RunAsync(DbCommand command)
    {
        if (_action is not { } action || !_matches!(command.CommandText))
        {
            return;
        }

        // Disarmed first: the action's own commands pass through here as well.
        _action = null;
        Hits++;
        await action();
    }
}
