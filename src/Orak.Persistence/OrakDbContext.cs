using System.Reflection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Orak.Persistence.Caching;
using Orak.SharedKernel.Tenancy;

namespace Orak.Persistence;

public sealed class OrakDbContext(
    DbContextOptions<OrakDbContext> options,
    ITenantContext tenantContext,
    OrakModelOptions modelOptions) : DbContext(options), IDataProtectionKeyContext
{
    public const string TenantFilterName = "Tenant";

    private static readonly MethodInfo TenantConvention = typeof(OrakDbContext)
        .GetMethod(nameof(ApplyTenantConvention), BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>Evaluated per query. Without a tenant it matches no row (fail closed).</summary>
    public Guid CurrentTenantId => tenantContext.TenantId ?? Guid.Empty;

    // Required by ASP.NET Core Data Protection; other entities are reached through Set<T>().
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    internal ITenantContext TenantContext => tenantContext;

    internal OrakModelOptions ModelOptions => modelOptions;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTimeOffset>()
            .HaveConversion<UtcDateTimeOffsetConverter>()
            .HaveColumnType("datetime2(3)");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys", Schemas.Platform);
        modelBuilder.ApplyConfiguration(new CacheInvalidationConfiguration());

        foreach (var assembly in modelOptions.Assemblies)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(assembly);
        }

        ApplyTenantConventions(modelBuilder);
    }

    private void ApplyTenantConventions(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            var type = entityType.ClrType;
            if (!typeof(ITenantOwned).IsAssignableFrom(type) || entityType.IsOwned())
            {
                continue;
            }

            if (typeof(IPlatformOwned).IsAssignableFrom(type))
            {
                throw new InvalidOperationException($"{type.Name} cannot be both tenant-owned and platform-owned.");
            }

            if (entityType.BaseType is { } baseType)
            {
                // Query filters only exist on the root of a hierarchy.
                if (!typeof(ITenantOwned).IsAssignableFrom(baseType.ClrType))
                {
                    throw new InvalidOperationException($"The root type of {type.Name} must be tenant-owned.");
                }

                continue;
            }

            TenantConvention.MakeGenericMethod(type).Invoke(this, [modelBuilder]);
        }
    }

    private void ApplyTenantConvention<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ITenantOwned
    {
        var entity = modelBuilder.Entity<TEntity>();

        entity.HasQueryFilter(
            TenantFilterName,
            e => EF.Property<Guid>(e, nameof(ITenantOwned.TenantId)) == CurrentTenantId);

        // As a concurrency token TenantId is part of every UPDATE/DELETE predicate, so an attached
        // stub carrying this tenant's id cannot reach another tenant's row.
        entity.Property<Guid>(nameof(ITenantOwned.TenantId))
            .IsConcurrencyToken()
            .ValueGeneratedNever();
    }
}
