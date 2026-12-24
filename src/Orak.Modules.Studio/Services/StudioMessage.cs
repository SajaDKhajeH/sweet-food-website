using Orak.Modules.Forms.Domain;

namespace Orak.Modules.Studio.Services;

/// <summary>An SMS about a request and what became of it.</summary>
public sealed record StudioMessage(
    Guid Id, StudioMessageKind Kind, string To, OutboxStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? SentAt, bool CanBeRetried);
