using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Content.Services;

namespace Orak.Modules.Content;

public static class ContentModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(ContentModuleRegistration).Assembly;

    public static IServiceCollection AddContentModule(this IServiceCollection services)
    {
        services.AddScoped<SiteSettingsService>();
        services.AddScoped<ISiteProfileReader, SiteProfileReader>();
        return services;
    }
}
