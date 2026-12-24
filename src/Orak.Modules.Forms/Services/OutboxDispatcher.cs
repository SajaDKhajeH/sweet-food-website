using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Forms.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Forms.Services;

/// <summary>
/// Sends what is in the outbox of any tenant. A message can arrive twice when the provider took it but its answer was
/// lost; it is never lost silently.
/// </summary>
public sealed class OutboxDispatcher(IServiceScopeFactory scopes, TimeProvider clock, ILogger<OutboxDispatcher> logger)
{
    public const int MaxAttempts = 8;

    /// <summary>A sent message is only good for an answer to "was it sent?", and it holds a mobile number.</summary>
    public static readonly TimeSpan KeepSentFor = TimeSpan.FromDays(30);

    public static readonly TimeSpan KeepFailedFor = TimeSpan.FromDays(90);

    private const int BatchSize = 50;

    private static readonly TimeSpan LongestDelay = TimeSpan.FromHours(6);

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        List<Due> due;
        await using (var scope = scopes.CreateAsyncScope())
        {
            // The only query across tenants; each message is then handled as its own tenant (MULTITENANCY.md §4).
            due = await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Set<OutboxMessage>()
                .IgnoreQueryFilters()
                .Where(m => m.Status == OutboxStatus.Pending && m.Channel == OutboxChannel.Sms && m.NextAttemptAt <= now)
                .OrderBy(m => m.NextAttemptAt).ThenBy(m => m.Id)
                .Take(BatchSize)
                .Select(m => new Due(m.Id, m.TenantId, m.Attempts))
                .ToListAsync(ct);
        }

        foreach (var message in due)
        {
            try
            {
                await SendAsync(message, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                // The claim has set the next attempt already.
                logger.LogError(e, "Outbox message {MessageId} of tenant {TenantId} failed", message.Id, message.TenantId);
            }
        }
    }

    /// <summary>Removes what is finished for long. Across tenants (MULTITENANCY.md §4).</summary>
    public async Task CleanAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var (sent, failed) = (now - KeepSentFor, now - KeepFailedFor);
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Set<OutboxMessage>()
            .IgnoreQueryFilters()
            .Where(m => (m.Status == OutboxStatus.Sent && m.SentAt < sent)
                || (m.Status == OutboxStatus.Failed && m.NextAttemptAt < failed))
            .ExecuteDeleteAsync(ct);
    }

    private async Task SendAsync(Due due, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(due.TenantId);
        var messages = scope.ServiceProvider.GetRequiredService<OrakDbContext>().Set<OutboxMessage>().Where(m => m.Id == due.Id);

        // Claimed first, so that two dispatchers, as during a deployment, do not both send it.
        var attempt = due.Attempts + 1;
        var next = clock.GetUtcNow() + DelayAfter(attempt);
        var claimed = await messages
            .Where(m => m.Status == OutboxStatus.Pending && m.Attempts == due.Attempts)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Attempts, attempt).SetProperty(m => m.NextAttemptAt, next), ct);
        if (claimed == 0)
        {
            return;
        }

        if (await messages.AsNoTracking().SingleOrDefaultAsync(ct) is not { } message)
        {
            // Taken back in this very moment.
            return;
        }

        if (await TrySendAsync(scope.ServiceProvider.GetRequiredService<ISmsSender>(), message, ct))
        {
            // Not cancelled: it was sent.
            await messages.ExecuteUpdateAsync(
                s => s.SetProperty(m => m.Status, OutboxStatus.Sent).SetProperty(m => m.SentAt, clock.GetUtcNow()), CancellationToken.None);
        }
        else if (attempt >= MaxAttempts)
        {
            await messages.ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, OutboxStatus.Failed), ct);
            logger.LogError("Outbox message {MessageId} of tenant {TenantId} was given up", due.Id, due.TenantId);
        }
    }

    private async Task<bool> TrySendAsync(ISmsSender sender, OutboxMessage message, CancellationToken ct)
    {
        try
        {
            return (await sender.SendAsync(message.ToSms(), ct)).IsSuccess;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // Counts as an attempt like any other, or a message that always breaks would be tried for ever.
            logger.LogError(e, "Outbox message {MessageId} of tenant {TenantId} broke the sender", message.Id, message.TenantId);
            return false;
        }
    }

    /// <returns>1, 4, 16 and 64 minutes, then 4 and 6 hours.</returns>
    internal static TimeSpan DelayAfter(int attempt)
    {
        var delay = TimeSpan.FromMinutes(Math.Pow(4, Math.Min(attempt, 6) - 1));
        return delay < LongestDelay ? delay : LongestDelay;
    }

    private sealed record Due(Guid Id, Guid TenantId, int Attempts);
}
