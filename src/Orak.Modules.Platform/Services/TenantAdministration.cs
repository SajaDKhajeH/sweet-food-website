using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

internal sealed class TenantAdministration(
    OrakDbContext db,
    ITenantContext tenantContext,
    IPlatformOperationScope platformScope,
    PlatformHosts platformHosts,
    IAuditService audit,
    ICacheInvalidationPublisher cache,
    TimeProvider timeProvider,
    ILogger<TenantAdministration> logger) : ITenantAdministration
{
    public async Task<Result> ActivateAsync(string slug, CancellationToken ct)
    {
        if (await FindAsync(slug, ct) is not { } tenant)
        {
            return Result.Failure(PlatformErrors.TenantNotFound);
        }

        var result = tenant.Activate(timeProvider.GetUtcNow());
        if (!result.IsSuccess)
        {
            return result;
        }

        using var platform = platformScope.Begin();
        using var scope = tenantContext.BeginScope(tenant.Id);
        audit.Record(new AuditEntry("Tenant.Activated", nameof(Tenant), tenant.Id));
        cache.Publish(CacheTags.Domains);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Tenant {TenantId} activated", tenant.Id);
        return result;
    }

    public async Task<Result<string>> SetPrimaryDomainAsync(string slug, string host, CancellationToken ct)
    {
        if (await FindAsync(slug, ct) is not { } tenant)
        {
            return Result.Failure<string>(PlatformErrors.TenantNotFound);
        }

        if (HostName.Normalize(host) is not { } hostname)
        {
            return Result.Failure<string>(PlatformErrors.DomainInvalid);
        }

        // The address a tenant has from the start can become the primary one again, but nobody adds another like it.
        var domain = await db.Set<TenantDomain>().SingleOrDefaultAsync(d => d.Hostname == hostname, ct);
        if (platformHosts.IsOnPlatformDomain(hostname) && domain?.TenantId != tenant.Id)
        {
            return Result.Failure<string>(PlatformErrors.DomainOnPlatform);
        }

        if (domain is not null && domain.TenantId != tenant.Id)
        {
            return Result.Failure<string>(PlatformErrors.DomainTaken);
        }

        using var platform = platformScope.Begin();
        using var scope = tenantContext.BeginScope(tenant.Id);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Saved first: the index allows one active primary per tenant at any moment.
        foreach (var previous in await db.Set<TenantDomain>()
            .Where(d => d.TenantId == tenant.Id && d.IsPrimary && d.Hostname != hostname)
            .ToListAsync(ct))
        {
            previous.StopBeingPrimary();
        }

        await db.SaveChangesAsync(ct);

        if (domain is null)
        {
            domain = TenantDomain.ForCustom(tenant, hostname);
            db.Add(domain);
        }

        domain.ActivateAsPrimary(timeProvider.GetUtcNow());
        audit.Record(new AuditEntry(
            "TenantDomain.MadePrimary",
            nameof(TenantDomain),
            domain.Id,
            new Dictionary<string, string> { ["hostname"] = hostname }));
        cache.Publish(CacheTags.Domains);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Tenant {TenantId} has the primary domain {Hostname}", tenant.Id, hostname);
        return Result.Success(hostname);
    }

    private async Task<Tenant?> FindAsync(string slug, CancellationToken ct)
    {
        var valid = TenantSlug.Validate(slug);
        return valid.IsSuccess ? await db.Set<Tenant>().SingleOrDefaultAsync(t => t.Slug == valid.Value, ct) : null;
    }
}
