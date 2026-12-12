using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Domain;

/// <summary>Append-only record of a security or business event.</summary>
internal sealed class AuditLog : Entity, IAppendOnly
{
    internal const int ActionMaxLength = 200;
    internal const int EntityTypeMaxLength = 200;
    internal const int IpHashMaxLength = 64;

    private AuditLog()
    {
    }

    public Guid? TenantId { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string EntityType { get; private set; } = string.Empty;

    public Guid? EntityId { get; private set; }

    public string DetailsJson { get; private set; } = string.Empty;

    public DateTimeOffset At { get; private set; }

    public string? IpHash { get; private set; }

    internal static AuditLog Create(
        Guid? tenantId,
        Guid? actorUserId,
        string action,
        string entityType,
        Guid? entityId,
        string detailsJson,
        DateTimeOffset at,
        string? ipHash = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);

        return new AuditLog
        {
            TenantId = tenantId,
            ActorUserId = actorUserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            DetailsJson = detailsJson,
            At = at,
            IpHash = ipHash,
        };
    }
}
