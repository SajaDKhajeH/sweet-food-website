using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Orak.Modules.Bakery;

public static class BakeryModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(BakeryModuleRegistration).Assembly;

    public static IServiceCollection AddBakeryModule(this IServiceCollection services) => services;
}
