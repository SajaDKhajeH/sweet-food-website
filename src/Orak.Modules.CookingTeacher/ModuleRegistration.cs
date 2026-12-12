using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Orak.Modules.CookingTeacher;

public static class CookingTeacherModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(CookingTeacherModuleRegistration).Assembly;

    public static IServiceCollection AddCookingTeacherModule(this IServiceCollection services) => services;
}
