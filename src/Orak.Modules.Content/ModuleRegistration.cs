using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Orak.Modules.Content;

public static class ContentModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(ContentModuleRegistration).Assembly;

    public static IServiceCollection AddContentModule(this IServiceCollection services) => services;
}
