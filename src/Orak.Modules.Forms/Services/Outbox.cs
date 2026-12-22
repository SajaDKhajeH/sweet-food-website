using Orak.Modules.Forms.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Messaging;

namespace Orak.Modules.Forms.Services;

/// <summary>Where modules leave messages for the current tenant.</summary>
public sealed class Outbox(OrakDbContext db, TimeProvider clock)
{
    /// <summary>
    /// Stages a message in the current unit of work: it is sent only if the caller's <c>SaveChanges</c> is committed.
    /// </summary>
    public void Add(SmsMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        db.Add(OutboxMessage.For(message, clock.GetUtcNow()));
    }
}
