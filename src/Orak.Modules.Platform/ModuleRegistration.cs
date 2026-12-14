using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform;

public static class PlatformModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(PlatformModuleRegistration).Assembly;

    public static IServiceCollection AddPlatformModule(this IServiceCollection services)
    {
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<ITenantDirectory, TenantDirectory>();
        return services;
    }
}
