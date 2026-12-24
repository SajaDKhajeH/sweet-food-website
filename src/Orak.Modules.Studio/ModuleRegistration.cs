using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Media.Services;
using Orak.Modules.Studio.Automation;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Studio;

public static class StudioModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(StudioModuleRegistration).Assembly;

    public static IServiceCollection AddStudioModule(this IServiceCollection services)
    {
        services.AddScoped<IVerticalTemplate, StudioVerticalTemplate>();
        services.AddScoped<IMediaOwnerNames, StudioMediaOwnerNames>();
        services.AddScoped<StudioStore>();
        services.AddScoped<OfferingService>();
        services.AddScoped<PortfolioService>();
        services.AddScoped<FilmStore>();
        services.AddScoped<FilmService>();
        services.AddSingleton<FilmCleanup>();
        services.AddScoped<TestimonialService>();
        services.AddScoped<CommonQuestionService>();
        services.AddScoped<TeamService>();
        services.AddScoped<StudioSettingsService>();
        services.AddScoped<StudioSetupReader>();
        services.AddScoped<StudioMessages>();
        services.AddScoped<StudioRequestWriter>();
        services.AddScoped<StudioRequestForm>();
        services.AddScoped<StudioRequestService>();
        services.AddScoped<ViewingLinkService>();
        services.AddScoped<ViewingCodeDelivery>();
        services.AddSingleton<ViewingCodes>();
        services.AddScoped<ViewingService>();
        services.AddScoped<StudioSiteReader>();
        services.AddScoped<StudioSitemapReader>();
        services.AddSingleton<AutomationDispatcher>();
        services.AddScoped<BookingAddressReader>();
        services.AddSingleton<BookingAddressRefresh>();
        services.AddSingleton<IAutomationSystem>(sp => new HttpAutomationSystem(
            HttpAutomationSystem.CreateClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5), AllowAutoRedirect = false }),
            sp.GetRequiredService<IOptions<StudioOptions>>(),
            sp.GetRequiredService<ILogger<HttpAutomationSystem>>()));
        return services;
    }
}
