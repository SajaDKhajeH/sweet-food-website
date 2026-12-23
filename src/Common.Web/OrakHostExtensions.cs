using System.Globalization;
using System.Net;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Orak.Modules.Bakery;
using Orak.Modules.Content;
using Orak.Modules.CookingTeacher;
using Orak.Modules.Forms;
using Orak.Modules.Identity;
using Orak.Modules.Media;
using Orak.Modules.Platform;
using Orak.Modules.Shop;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;
using Serilog;
using Serilog.Events;

namespace Orak.Web.Common;

/// <summary>Composition shared by the Public and CMS hosts.</summary>
internal static class OrakHostExtensions
{
    public const string Culture = "fa-IR";

    /// <summary>Of the health checks that <c>/health/ready</c> asks.</summary>
    public const string ReadyTag = "ready";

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
            CookingTeacherModuleRegistration.Assembly,
            ShopModuleRegistration.Assembly);

        services.AddPlatformModule()
            .AddIdentityModule()
            .AddMediaModule()
            .AddContentModule()
            .AddFormsModule()
            .AddBakeryModule()
            .AddCookingTeacherModule()
            .AddShopModule();

        services.Replace(ServiceDescriptor.Scoped<IClientIpHashProvider, HttpClientIpHashProvider>());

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
                    writesStorage),
                failureStatus: null,
                tags: [ReadyTag]));
    }

    /// <summary>Must be the first middleware of the pipeline.</summary>
    public static void UseOrakDefaults(this WebApplication app)
    {
        app.WarnOfTestPayments();
        app.UseTrustedForwardedHeaders();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(o =>
        {
            // The static logger is left alone (AddOrakLogging), and it is the one used unless this one is named.
            o.Logger = app.Services.GetRequiredService<Serilog.ILogger>();

            // The link of an order is the key to it, so it stays out of the log.
            o.GetMessageTemplateProperties = (context, path, elapsed, status) =>
            [
                new LogEventProperty("RequestMethod", new ScalarValue(context.Request.Method)),
                new LogEventProperty("RequestPath", new ScalarValue(LogRedaction.MaskOrderLink(path))),
                new LogEventProperty("StatusCode", new ScalarValue(status)),
                new LogEventProperty("Elapsed", new ScalarValue(elapsed)),
            ];
            o.EnrichDiagnosticContext =
                (diagnostics, context) => diagnostics.Set("Host", context.Request.Host.Host);
        });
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

    // Only Production refuses a test gateway at the start, and a wrong environment name is easily overlooked.
    private static void WarnOfTestPayments(this WebApplication app)
    {
        if (app.Services.GetRequiredService<IOptions<PaymentOptions>>().Value.IsTest)
        {
            app.Logger.LogWarning(
                "This is a test site ({Environment}): orders are paid without real money", app.Environment.EnvironmentName);
        }
    }

    // Takes the client address and scheme from a configured proxy only. X-Forwarded-Host is left alone: the
    // tenant is resolved from the Host header (ADR-0003). Without a proxy the middleware is not added at all,
    // because with nothing to compare against it may believe any sender.
    private static void UseTrustedForwardedHeaders(this WebApplication app)
    {
        var proxies = app.Services.GetRequiredService<IOptions<PlatformOptions>>().Value.TrustedProxies;
        if (proxies.Count == 0)
        {
            return;
        }

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        };

        // The defaults trust loopback.
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var proxy in proxies)
        {
            options.KnownProxies.Add(IPAddress.Parse(proxy));
        }

        app.UseForwardedHeaders(options);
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
