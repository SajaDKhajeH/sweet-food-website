using Orak.Modules.Forms.Domain;

namespace Orak.Modules.Forms.Services;

/// <summary>What became of a message.</summary>
/// <param name="Template">What it says.</param>
/// <param name="SentAt">When the provider took it, which is not yet the telephone.</param>
/// <param name="CanBeRetried">It failed, and not too often.</param>
public sealed record OutboxItem(
    Guid Id, string Template, string To, OutboxStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? SentAt, bool CanBeRetried);
