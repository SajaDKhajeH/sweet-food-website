using Microsoft.EntityFrameworkCore;
using Orak.Modules.Forms.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Messaging;

namespace Orak.Modules.Forms.Services;

/// <summary>
/// Where modules leave messages for the current tenant, and see what became of them. The caller checks who may.
/// </summary>
public sealed class Outbox(OrakDbContext db, TimeProvider clock)
{
    /// <summary>Each one costs money and disturbs somebody.</summary>
    public const int MaxRetries = 5;

    private IQueryable<OutboxMessage> Messages => db.Set<OutboxMessage>().Where(m => m.Channel == OutboxChannel.Sms);

    /// <summary>
    /// Stages a message in the current unit of work: it is sent only if the caller's <c>SaveChanges</c> is committed.
    /// </summary>
    /// <param name="message">What to send.</param>
    /// <param name="relatedEntityId">What it is about, to find it again.</param>
    public void Add(SmsMessage message, Guid? relatedEntityId = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        db.Add(OutboxMessage.For(message, clock.GetUtcNow(), relatedEntityId));
    }

    /// <returns>The oldest first. Old ones are deleted (<see cref="OutboxDispatcher"/>).</returns>
    public async Task<IReadOnlyList<OutboxItem>> ListAsync(Guid relatedEntityId, CancellationToken ct) =>
        await Messages.AsNoTracking()
            .Where(m => m.RelatedEntityId == relatedEntityId)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Select(m => new OutboxItem(
                m.Id,
                m.Subject,
                m.To,
                m.Status,
                m.CreatedAt,
                m.SentAt,
                m.Status == OutboxStatus.Failed && m.Attempts < OutboxDispatcher.MaxAttempts + MaxRetries))
            .ToListAsync(ct);

    /// <returns>What the messages were about that were given up since a moment.</returns>
    public async Task<IReadOnlyList<Guid>> ListFailedAsync(DateTimeOffset since, CancellationToken ct) =>
        await Messages
            .Where(m => m.Status == OutboxStatus.Failed && m.CreatedAt >= since && m.RelatedEntityId != null)
            .Select(m => m.RelatedEntityId!.Value)
            .Distinct()
            .ToListAsync(ct);

    /// <param name="failedSince">Those given up earlier do not count.</param>
    /// <param name="lateBefore">What waited since then should have been sent.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>How many messages were given up, and how many wait for too long.</returns>
    public async Task<(int Failed, int Late)> CountStuckAsync(DateTimeOffset failedSince, DateTimeOffset lateBefore, CancellationToken ct) =>
        (await Messages.CountAsync(m => m.Status == OutboxStatus.Failed && m.CreatedAt >= failedSince, ct),
            await Messages.CountAsync(m => m.Status == OutboxStatus.Pending && m.CreatedAt < lateBefore, ct));

    /// <summary>Gives a message that failed one more try, at once.</summary>
    /// <returns>False when it did not fail or was tried too often.</returns>
    public async Task<bool> TryRetryAsync(Guid id, Guid relatedEntityId, CancellationToken ct) =>
        await Messages
            .Where(m => m.Id == id && m.RelatedEntityId == relatedEntityId
                && m.Status == OutboxStatus.Failed && m.Attempts < OutboxDispatcher.MaxAttempts + MaxRetries)
            .ExecuteUpdateAsync(
                s => s.SetProperty(m => m.Status, OutboxStatus.Pending).SetProperty(m => m.NextAttemptAt, clock.GetUtcNow()), ct) == 1;

    /// <summary>Sends what has not arrived yet to another number, because the first one was wrong.</summary>
    /// <param name="relatedEntityId">What the messages are about.</param>
    /// <param name="template">Only those that say this.</param>
    /// <param name="to">The right number.</param>
    /// <param name="ct">Cancels the operation.</param>
    public Task RedirectAsync(Guid relatedEntityId, string template, string to, CancellationToken ct) =>
        Messages
            .Where(m => m.RelatedEntityId == relatedEntityId && m.Subject == template && m.Status != OutboxStatus.Sent)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.To, to), ct);

    /// <summary>Takes back what has not arrived yet, because it is no longer true.</summary>
    /// <param name="relatedEntityId">What the messages are about.</param>
    /// <param name="template">Only those that say this.</param>
    /// <param name="ct">Cancels the operation.</param>
    public Task DropAsync(Guid relatedEntityId, string template, CancellationToken ct) =>
        Messages
            .Where(m => m.RelatedEntityId == relatedEntityId && m.Subject == template && m.Status != OutboxStatus.Sent)
            .ExecuteDeleteAsync(ct);

    /// <summary>Forgets every message about something that is deleted; each holds the number of a person.</summary>
    public Task DeleteAsync(Guid relatedEntityId, CancellationToken ct) =>
        Messages.Where(m => m.RelatedEntityId == relatedEntityId).ExecuteDeleteAsync(ct);
}
