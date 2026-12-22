using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Media.Storage;

namespace Orak.Modules.Media;

public static class MediaModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(MediaModuleRegistration).Assembly;

    public static IServiceCollection AddMediaModule(this IServiceCollection services)
    {
        services.AddScoped<IFileStorage, LocalDiskFileStorage>();
        return services;
    }
}
