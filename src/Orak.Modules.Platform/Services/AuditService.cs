using System.Text.Json;
using System.Text.Json.Serialization;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

// Only stages the row: saving is left to the caller, so the entry commits or rolls back with the change.
internal sealed class AuditService(
    OrakDbContext db,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    IClientIpHashProvider clientIp,
    TimeProvider timeProvider) : IAuditService
{
    public void Record(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var details = entry.Details is null
            ? "{}"
            : JsonSerializer.Serialize(entry.Details, AuditJsonContext.Default.IReadOnlyDictionaryStringString);

        db.Add(AuditLog.Create(
            tenantContext.TenantId,
            currentUser.UserId,
            entry.Action,
            entry.EntityType,
            entry.EntityId,
            details,
            timeProvider.GetUtcNow(),
            clientIp.GetIpHash()));
    }
}

[JsonSerializable(typeof(IReadOnlyDictionary<string, string>))]
internal sealed partial class AuditJsonContext : JsonSerializerContext;
