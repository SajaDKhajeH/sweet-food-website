using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Provisioning;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Platform.Services;

internal sealed class TenantProvisioningService(
    OrakDbContext db,
    ITenantContext tenantContext,
    IPlatformOperationScope platformScope,
    PlatformHosts platformHosts,
    IOptions<PlatformOptions> options,
    ITenantOwnerCreator ownerCreator,
    IEnumerable<ITenantDefaults> defaults,
    IEnumerable<IVerticalTemplate> templates,
    IVerticalCatalog verticals,
    IAuditService audit,
    TimeProvider timeProvider,
    ILogger<TenantProvisioningService> logger) : ITenantProvisioningService
{
    // Trial length is undecided (Q-01), and nothing acts on the date yet.
    private static readonly TimeSpan TrialLength = TimeSpan.FromDays(30);

    public async Task<Result<ProvisionedTenant>> ProvisionAsync(
        string name,
        string slug,
        Vertical vertical,
        string ownerName,
        string ownerMobile,
        CancellationToken ct)
    {
        var created = Tenant.Create(name, slug, vertical);
        if (!created.IsSuccess)
        {
            return Result.Failure<ProvisionedTenant>(created.Error!);
        }

        var tenant = created.Value;
        var free = await CheckSlugAsync(tenant.Slug, ct);
        if (!free.IsSuccess)
        {
            return Result.Failure<ProvisionedTenant>(free.Error!);
        }

        var domain = TenantDomain.ForPlatform(tenant, options.Value.PlatformDomain);

        var planId = await db.Set<Plan>().Where(p => p.Code == PlanSeeder.TrialCode).Select(p => p.Id).SingleAsync(ct);

        // Everything below is written together or not at all: leaving early rolls back.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        using var platform = platformScope.Begin();

        var now = timeProvider.GetUtcNow();
        db.AddRange(
            tenant,
            domain,
            Subscription.StartTrial(tenant.Id, planId, now, now + TrialLength, now, now + TrialLength));
        await db.SaveChangesAsync(ct);

        using var scope = tenantContext.BeginScope(tenant.Id);
        audit.Record(new AuditEntry(
            "Tenant.Created",
            nameof(Tenant),
            tenant.Id,
            new Dictionary<string, string> { ["slug"] = tenant.Slug, ["vertical"] = vertical.ToString() }));

        var owner = await ownerCreator.CreateAsync(ownerMobile, ownerName, ct);
        if (!owner.IsSuccess)
        {
            // What was rolled back must not be taken for stored by whoever uses this context next.
            db.ChangeTracker.Clear();
            return Result.Failure<ProvisionedTenant>(owner.Error!);
        }

        foreach (var module in defaults)
        {
            module.Add(tenant.Name, ownerMobile);
        }

        var definition = verticals.Get(vertical);
        foreach (var template in templates.Where(t => definition.HasModule(t.Module)))
        {
            await template.SeedAsync(definition, ct);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Tenant {TenantId} created with slug {Slug}", tenant.Id, tenant.Slug);
        return Result.Success(new ProvisionedTenant(tenant.Id, domain.Hostname, owner.Value));
    }

    public async Task<Result<string>> CheckSlugAsync(string? slug, CancellationToken ct)
    {
        var valid = TenantSlug.Validate(slug);
        if (!valid.IsSuccess)
        {
            return valid;
        }

        // A CMS host whose label is not on the reserved list would otherwise give a site that never answers.
        var hostname = $"{valid.Value}.{options.Value.PlatformDomain}".ToLowerInvariant();
        if (!platformHosts.CanLeadToTenant(hostname))
        {
            return Result.Failure<string>(PlatformErrors.SlugReserved);
        }

        return await db.Set<Tenant>().AnyAsync(t => t.Slug == valid.Value, ct)
            ? Result.Failure<string>(PlatformErrors.SlugTaken)
            : Result.Success(hostname);
    }
}
