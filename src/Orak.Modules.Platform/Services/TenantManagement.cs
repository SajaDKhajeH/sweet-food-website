using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

/// <summary>
/// What a SuperAdmin does to tenants in the CMS (CMS-UX.md §3.1). It names the tenant itself, unlike everything a
/// tenant's own user can call. The public app follows within seconds (DOMAIN-MANAGEMENT.md §3).
/// </summary>
public sealed class TenantManagement(
    OrakDbContext db,
    ITenantProvisioningService provisioning,
    ITenantAdministration administration,
    ITenantContext tenantContext,
    IPermissionGuard guard,
    IAuditService audit,
    ICacheInvalidationPublisher cache,
    IOptions<PlatformOptions> options,
    TimeProvider timeProvider,
    ILogger<TenantManagement> logger)
{
    public const int NameMaxLength = Tenant.NameMaxLength;
    public const int HostMaxLength = 253;
    public const int SlugMaxLength = TenantSlug.MaxLength;
    public const int ReasonMaxLength = Tenant.ReasonMaxLength;

    /// <inheritdoc cref="ITenantProvisioningService.CheckSlugAsync"/>
    public async Task<Result<string>> CheckSlugAsync(string? slug, CancellationToken ct) =>
        guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied
            ? Result.Failure<string>(denied.Error!)
            : await provisioning.CheckSlugAsync(slug, ct);

    /// <inheritdoc cref="ITenantProvisioningService.ProvisionAsync"/>
    public async Task<Result<ProvisionedTenant>> CreateAsync(
        string? name, string? slug, Vertical vertical, string? ownerName, string? ownerMobile, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<ProvisionedTenant>(denied.Error!);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        return await provisioning.ProvisionAsync(
            name ?? string.Empty, slug ?? string.Empty, vertical, ownerName ?? string.Empty, ownerMobile ?? string.Empty, ct);
    }

    /// <summary>The name in the lists of the platform. The site shows the business name of its own settings.</summary>
    public Task<Result> RenameAsync(Guid id, string? name, CancellationToken ct) =>
        ChangeAsync(id, "Tenant.Renamed", null, tenant => tenant.Rename(name), ct);

    /// <summary>
    /// Corrects the address of a site that is still being set up, with its host on the platform domain. The old address is
    /// free again and leads nowhere; a domain of the customer stays as it is.
    /// </summary>
    public async Task<Result> ChangeSlugAsync(Guid id, string? slug, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return denied;
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        if (await db.Set<Tenant>().SingleOrDefaultAsync(t => t.Id == id, ct) is not { } tenant)
        {
            return Result.Failure(PlatformErrors.TenantNotFound);
        }

        var valid = TenantSlug.Validate(slug);
        var before = tenant.Slug;
        if (valid.IsSuccess && valid.Value == before)
        {
            return Result.Success();
        }

        var free = await provisioning.CheckSlugAsync(slug, ct);
        if (!free.IsSuccess)
        {
            return free;
        }

        var changed = tenant.ChangeSlug(valid.Value);
        if (!changed.IsSuccess)
        {
            return changed;
        }

        var domain = await db.Set<TenantDomain>().SingleAsync(d => d.TenantId == id && d.Kind == DomainKind.PlatformSubdomain, ct);
        domain.MoveOnPlatform(tenant, options.Value.PlatformDomain);

        using var scope = tenantContext.BeginScope(id);
        audit.Record(new AuditEntry(
            "Tenant.SlugChanged", nameof(Tenant), id, new Dictionary<string, string> { ["from"] = before, ["to"] = tenant.Slug }));
        cache.Publish(CacheTags.Domains);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Tenant {TenantId} moved to slug {Slug}", id, tenant.Slug);
        return Result.Success();
    }

    /// <summary>Ends the setup: the site goes public.</summary>
    public Task<Result> ActivateAsync(Guid id, CancellationToken ct) =>
        ChangeAsync(id, "Tenant.Activated", null, tenant => tenant.Activate(timeProvider.GetUtcNow()), ct);

    /// <summary>
    /// The site answers 503, nobody of the tenant can sign in, and open sessions end at their next check
    /// (SECURITY.md §2).
    /// </summary>
    public Task<Result> SuspendAsync(Guid id, string? reason, CancellationToken ct) =>
        ChangeWithReasonAsync(id, "Tenant.Suspended", reason, (tenant, valid) => tenant.Suspend(valid), ct);

    /// <summary>As suspended, but the site answers like an address that does not exist.</summary>
    public Task<Result> ArchiveAsync(Guid id, string? reason, CancellationToken ct) =>
        ChangeWithReasonAsync(id, "Tenant.Archived", reason, (tenant, _) => tenant.Archive(), ct);

    /// <summary>Undoes a suspension or an archiving.</summary>
    public Task<Result> ReactivateAsync(Guid id, string? reason, CancellationToken ct) =>
        ChangeWithReasonAsync(id, "Tenant.Reactivated", reason, (tenant, _) => tenant.Reactivate(), ct);

    /// <summary>
    /// Makes a host the primary address: a new one, or one the tenant has already. All others lead there from now on, so
    /// its DNS and certificate must be ready (DOMAIN-MANAGEMENT.md §5).
    /// </summary>
    public async Task<Result> SetPrimaryDomainAsync(Guid id, string? host, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return denied;
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        return await db.Set<Tenant>().Where(t => t.Id == id).Select(t => t.Slug).SingleOrDefaultAsync(ct) is { } slug
            ? await administration.SetPrimaryDomainAsync(slug, host ?? string.Empty, ct)
            : Result.Failure(PlatformErrors.TenantNotFound);
    }

    private async Task<Result> ChangeWithReasonAsync(
        Guid id, string action, string? reason, Func<Tenant, string, Result> change, CancellationToken ct)
    {
        var valid = Tenant.ValidateReason(reason);
        return await ChangeAsync(
            id, action, valid.IsSuccess ? valid.Value : null, t => valid.IsSuccess ? change(t, valid.Value) : valid, ct);
    }

    private async Task<Result> ChangeAsync(
        Guid id, string action, string? reason, Func<Tenant, Result> change, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return denied;
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        if (await db.Set<Tenant>().SingleOrDefaultAsync(t => t.Id == id, ct) is not { } tenant)
        {
            return Result.Failure(PlatformErrors.TenantNotFound);
        }

        var result = change(tenant);
        if (!result.IsSuccess || db.Entry(tenant).State == EntityState.Unchanged)
        {
            return result;
        }

        using var scope = tenantContext.BeginScope(tenant.Id);
        audit.Record(new AuditEntry(
            action,
            nameof(Tenant),
            tenant.Id,
            reason is null ? null : new Dictionary<string, string> { ["reason"] = reason }));
        cache.Publish(CacheTags.Domains);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("{Action} for tenant {TenantId}", action, tenant.Id);
        return result;
    }
}
