using Orak.Modules.Forms.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>An SMS about an order and what became of it.</summary>
public sealed record OrderFileMessage(
    Guid Id,
    OrderMessageKind Kind,
    string Mobile,
    OutboxStatus Status,
    DateTimeOffset QueuedAt,
    DateTimeOffset? SentAt,
    bool CanBeRetried);
