using System.Text.Json;
using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Forms.Domain;

/// <summary>A message that is sent after the change it tells about was saved (ADR-0013).</summary>
internal sealed class OutboxMessage : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public OutboxChannel Channel { get; private set; }

    public string To { get; private set; } = string.Empty;

    /// <summary>For an SMS the name of its template.</summary>
    public string Subject { get; private set; } = string.Empty;

    /// <summary>For an SMS the values of the template, as JSON.</summary>
    public string Body { get; private set; } = string.Empty;

    /// <summary>What it is about, such as an order.</summary>
    public Guid? RelatedEntityId { get; private set; }

    public OutboxStatus Status { get; private set; }

    /// <summary>Counted when one begins, so that one that never ends counts too.</summary>
    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public static OutboxMessage For(SmsMessage message, DateTimeOffset now, Guid? relatedEntityId = null) => new()
    {
        Channel = OutboxChannel.Sms,
        To = message.To,
        Subject = message.Template,
        Body = JsonSerializer.Serialize(new SmsValues(message.Code, message.Value, message.Name)),
        RelatedEntityId = relatedEntityId,
        Status = OutboxStatus.Pending,
        NextAttemptAt = now,
    };

    public SmsMessage ToSms()
    {
        var values = JsonSerializer.Deserialize<SmsValues>(Body)!;
        return new SmsMessage(To, Subject, values.Code, values.Value, values.Name);
    }

    private sealed record SmsValues(string Code, string? Value, string? Name);
}
