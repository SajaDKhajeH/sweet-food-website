using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Orak.Modules.Identity;

public static class IdentityModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(IdentityModuleRegistration).Assembly;

    public static IServiceCollection AddIdentityModule(this IServiceCollection services) => services;
}
