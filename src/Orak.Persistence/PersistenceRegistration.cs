using System.Reflection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Orak.Persistence.Caching;
using Orak.Persistence.Tenancy;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Persistence;

public static class PersistenceRegistration
{
    public const string ConnectionStringName = "Orak";

    // Both apps share one key ring (ADR-0004), so the application name must match.
    private const string DataProtectionApplicationName = "OrakWebPlatform";

    public static IServiceCollection AddOrakPersistence(this IServiceCollection services, params Assembly[] moduleAssemblies)
    {
        services.AddSingleton(new OrakModelOptions(moduleAssemblies));
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<ITenantContextAccessor>(sp => sp.GetRequiredService<TenantContext>());
        services.TryAddScoped<ICurrentUser, AnonymousCurrentUser>();
        services.TryAddScoped<IClientIpHashProvider, NoClientIpHashProvider>();
        services.TryAddScoped<IPlatformOperationScope, PlatformOperationScope>();

        services.AddScoped<ICacheInvalidationPublisher, CacheInvalidationPublisher>();
        services.TryAddScoped<ITenantCache, NoTenantCache>();

        services.AddScoped<AuditStampInterceptor>();
        services.AddScoped<TenantGuardInterceptor>();

        services.AddDbContext<OrakDbContext>((sp, options) => options
            .UseSqlServer(sp.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName))
            // Modules without entities yet are expected.
            .ConfigureWarnings(w => w.Ignore(CoreEventId.NoEntityTypeConfigurationsWarning))
            .ReplaceService<IModelCacheKeyFactory, OrakModelCacheKeyFactory>()
            .AddInterceptors(
                sp.GetRequiredService<AuditStampInterceptor>(),
                sp.GetRequiredService<TenantGuardInterceptor>()));

        var protection = services.AddDataProtection()
            .SetApplicationName(DataProtectionApplicationName)
            .PersistKeysToDbContext<OrakDbContext>();
        if (OperatingSystem.IsWindows())
        {
            // The keys open the merchant codes that are in the same database, so a copy of it must not be enough. For the
            // machine, not the account: the two apps run as different ones.
            protection.ProtectKeysWithDpapi(protectToLocalMachine: true);
        }

        return services;
    }
}
