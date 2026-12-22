using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Forms.Services;
using Orak.Modules.Forms.Sms;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Messaging;

namespace Orak.Modules.Forms;

public static class FormsModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(FormsModuleRegistration).Assembly;

    public static IServiceCollection AddFormsModule(this IServiceCollection services)
    {
        services.AddScoped<Outbox>();
        services.AddSingleton<OutboxDispatcher>();

        services.AddSingleton<FakeSmsSender>();
        services.AddSingleton<ISmsSender>(sp =>
            sp.GetRequiredService<IOptions<SmsOptions>>().Value.Provider == SmsOptions.KavenegarProvider
                ? new KavenegarSmsSender(
                    KavenegarSmsSender.CreateClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }),
                    sp.GetRequiredService<IOptions<SmsOptions>>(),
                    sp.GetRequiredService<ILogger<KavenegarSmsSender>>())
                : sp.GetRequiredService<FakeSmsSender>());
        return services;
    }
}
