using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Options;
using Orak.Modules.Bakery;
using Orak.Modules.Content;
using Orak.Modules.CookingTeacher;
using Orak.Modules.Forms;
using Orak.Modules.Identity;
using Orak.Modules.Media;
using Orak.Modules.Platform;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Time;
using Serilog;
using Serilog.Events;

namespace Orak.Web.Common;

/// <summary>Composition shared by the Public and CMS hosts.</summary>
internal static class OrakHostExtensions
{
    public const string Culture = "fa-IR";

    private const string ReadyTag = "ready";

    public static void AddOrakDefaults(this WebApplicationBuilder builder, bool writesStorage)
    {
        var services = builder.Services;

        builder.AddOrakLogging();
        builder.AddOrakOptions();

        services.AddOrakPersistence(
            PlatformModuleRegistration.Assembly,
            IdentityModuleRegistration.Assembly,
            MediaModuleRegistration.Assembly,
            ContentModuleRegistration.Assembly,
            FormsModuleRegistration.Assembly,
            BakeryModuleRegistration.Assembly,
            CookingTeacherModuleRegistration.Assembly);

        services.AddPlatformModule()
            .AddIdentityModule()
            .AddMediaModule()
            .AddContentModule()
            .AddFormsModule()
            .AddBakeryModule()
            .AddCookingTeacherModule();

        services.AddLocalization();
        services.AddWebEncoders(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
        services.AddSingleton<IDateFormatter, JalaliDateFormatter>();
        services.AddExceptionHandler<ErrorPageExceptionHandler>();

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: [ReadyTag])
            .Add(new Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckRegistration(
                "storage",
                sp => new StorageHealthCheck(
                    sp.GetRequiredService<IOptions<StorageOptions>>(),
                    sp.GetRequiredService<IHostEnvironment>(),
                    writesStorage),
                failureStatus: null,
                tags: [ReadyTag]));
    }

    /// <summary>Must be the first middleware of the pipeline.</summary>
    public static void UseOrakDefaults(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(o => o.EnrichDiagnosticContext =
            (diagnostics, context) => diagnostics.Set("Host", context.Request.Host.Host));
        app.UseExceptionHandler(_ => { });

        var culture = new CultureInfo(Culture);
        app.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture(culture),
            SupportedCultures = [culture],
            SupportedUICultures = [culture],
            RequestCultureProviders = [],
        });

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) });
    }

    private static void AddOrakLogging(this WebApplicationBuilder builder)
    {
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSerilog(
            (services, logger) =>
            {
                var path = builder.Configuration["Logging:FilePath"] ?? "logs/orak-.json";

                logger
                    .MinimumLevel.Information()
                    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
                    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
                    .Enrich.FromLogContext()
                    .Enrich.With(new TenantLogEnricher(services.GetRequiredService<IHttpContextAccessor>()))
                    .WriteTo.File(
                        new MaskingTextFormatter(),
                        Path.GetFullPath(path, builder.Environment.ContentRootPath),
                        rollingInterval: RollingInterval.Day,
                        retainedFileCountLimit: 30);

                if (builder.Environment.IsDevelopment())
                {
                    logger.WriteTo.Console(new MaskingTextFormatter());
                }
            },
            preserveStaticLogger: true);
    }
}
