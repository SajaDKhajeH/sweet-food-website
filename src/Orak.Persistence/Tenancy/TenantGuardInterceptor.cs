using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Persistence.Tenancy;

/// <summary>The write side of tenant isolation (MULTITENANCY.md §3).</summary>
internal sealed class TenantGuardInterceptor(
    ICurrentUser currentUser,
    IPlatformOperationScope platformScope,
    ILogger<TenantGuardInterceptor> logger) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Guard((OrakDbContext)eventData.Context!);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Guard((OrakDbContext)eventData.Context!);
        return ValueTask.FromResult(result);
    }

    private void Guard(OrakDbContext context)
    {
        context.ChangeTracker.DetectChanges();

        var pending = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var entry in pending)
        {
            if (entry.Entity is ITenantOwned)
            {
                GuardTenantOwned(entry, context.TenantContext.TenantId);
            }
            else if (entry.Entity is IAppendOnly)
            {
                GuardAppendOnly(entry);
            }
            else if (entry.Entity is IPlatformOwned
                && !platformScope.IsActive
                && !currentUser.IsInRole(Roles.SuperAdmin))
            {
                throw Violation(entry, "platform-owned data may only be written by a platform operation");
            }
        }
    }

    // Anyone may add (a login or an operator command has no role yet); nobody may change history.
    private void GuardAppendOnly(EntityEntry entry)
    {
        if (entry.State == EntityState.Added)
        {
            return;
        }

        var entity = entry.Metadata.ClrType.Name;
        logger.LogError("Append-only violation on {Entity} ({State})", entity, entry.State);
        throw new InvalidOperationException($"{entity} is append-only: it cannot be updated or deleted.");
    }

    private void GuardTenantOwned(EntityEntry entry, Guid? tenantId)
    {
        if (tenantId is not { } current)
        {
            throw Violation(entry, "no tenant context is resolved");
        }

        var property = entry.Property(nameof(ITenantOwned.TenantId));

        if (entry.State == EntityState.Added)
        {
            var value = (Guid)property.CurrentValue!;
            if (value == Guid.Empty)
            {
                property.CurrentValue = current;
            }
            else if (value != current)
            {
                throw Violation(entry, "the entity was created for another tenant");
            }
        }
        else if ((Guid)property.OriginalValue! != current || (Guid)property.CurrentValue! != current)
        {
            throw Violation(entry, "the entity belongs to another tenant");
        }
    }

    private TenantIsolationException Violation(EntityEntry entry, string reason)
    {
        var entity = entry.Metadata.ClrType.Name;
        logger.LogError("Tenant isolation violation on {Entity} ({State}): {Reason}", entity, entry.State, reason);
        return new TenantIsolationException($"Tenant isolation violation on {entity}: {reason}.");
    }
}
