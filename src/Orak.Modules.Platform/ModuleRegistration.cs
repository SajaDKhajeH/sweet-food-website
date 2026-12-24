using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Seeding;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Platform;

public static class PlatformModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(PlatformModuleRegistration).Assembly;

    public static IServiceCollection AddPlatformModule(this IServiceCollection services)
    {
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<ITenantDirectory, TenantDirectory>();
        services.AddScoped<IPlanLimits, PlanLimits>();
        services.AddSingleton<DomainCache>();
        services.AddSingleton<PlatformHosts>();
        services.AddScoped<IDomainResolver, DomainResolver>();
        services.AddScoped<IDataSeeder, PlanSeeder>();
        services.AddScoped<ITenantProvisioningService, TenantProvisioningService>();
        services.AddScoped<ITenantAdministration, TenantAdministration>();
        services.AddScoped<TenantManagement>();
        services.AddScoped<PlatformTenantQueries>();
        services.AddScoped<PlatformSettingsService>();
        services.AddScoped<IFooterCreditReader, FooterCreditReader>();
        services.AddSingleton<ISupportContactReader, SupportContactReader>();
        services.AddScoped<AuditLogReader>();
        services.AddScoped<TenantAuditReader>();
        services.AddSingleton<IVerticalCatalog, VerticalCatalog>();
        services.AddScoped<TenantModules>();
        return services;
    }
}
