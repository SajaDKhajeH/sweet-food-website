using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Content.Services;
using Orak.SharedKernel.Provisioning;

namespace Orak.Modules.Content;

public static class ContentModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(ContentModuleRegistration).Assembly;

    public static IServiceCollection AddContentModule(this IServiceCollection services)
    {
        services.AddScoped<SiteSettingsService>();
        services.AddScoped<AnnouncementService>();
        services.AddScoped<ITenantDefaults, SiteSettingsDefaults>();
        services.AddScoped<ISiteProfileReader, SiteProfileReader>();
        services.AddScoped<Redirects>();
        services.AddScoped<IMovedPageReader>(sp => sp.GetRequiredService<Redirects>());
        services.AddScoped<IOwnerContactReader, OwnerContactReader>();
        return services;
    }
}
