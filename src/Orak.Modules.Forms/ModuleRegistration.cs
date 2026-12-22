using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Forms.Sms;
using Orak.SharedKernel.Messaging;

namespace Orak.Modules.Forms;

public static class FormsModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(FormsModuleRegistration).Assembly;

    public static IServiceCollection AddFormsModule(this IServiceCollection services)
    {
        // The only sender until the Kavenegar adapter exists (F-FND-10); options validation rejects any other.
        services.AddSingleton<FakeSmsSender>();
        services.AddSingleton<ISmsSender>(sp => sp.GetRequiredService<FakeSmsSender>());
        return services;
    }
}
