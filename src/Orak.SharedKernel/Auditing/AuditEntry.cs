namespace Orak.SharedKernel.Auditing;

/// <summary>What happened. Tenant, actor and time are determined by the audit service, not the caller.</summary>
/// <param name="Action">Stable <c>Subject.Verb</c> name, for example <c>User.Created</c>.</param>
/// <param name="EntityType">Canonical entity name (DOMAIN-MODEL.md).</param>
/// <param name="EntityId">Absent when the event has no entity, such as a failed login for an unknown account.</param>
/// <param name="Details">Additional facts. Never PII or secrets.</param>
public sealed record AuditEntry(
    string Action,
    string EntityType,
    Guid? EntityId,
    IReadOnlyDictionary<string, string>? Details = null);
