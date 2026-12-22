namespace Orak.Modules.Platform.Services;

/// <param name="At">When it happened.</param>
/// <param name="Action">Stable <c>Subject.Verb</c> name.</param>
/// <param name="ActorUserId">Null for operator commands, workers and visitors.</param>
/// <param name="AccountId">The account it was done to, when it was done to one.</param>
/// <param name="TenantId">Null when it belongs to no tenant.</param>
/// <param name="TenantName">Null as well when the tenant has no row.</param>
/// <param name="Details">Additional facts, as recorded.</param>
public sealed record AuditItem(
    Guid Id,
    DateTimeOffset At,
    string Action,
    Guid? ActorUserId,
    Guid? AccountId,
    Guid? TenantId,
    string? TenantName,
    IReadOnlyDictionary<string, string> Details);
