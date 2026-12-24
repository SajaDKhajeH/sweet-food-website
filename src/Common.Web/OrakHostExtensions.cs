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
using Orak.Modules.Studio;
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

    // At most 6 GB, whatever anybody sends us.
    private const long LogFileBytes = 100 * 1024 * 1024;
    private const int LogFiles = 60;

    private static readonly TimeSpan LogLifetime = TimeSpan.FromDays(30);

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
            ShopModuleRegistration.Assembly,
            StudioModuleRegistration.Assembly);

        services.AddPlatformModule()
            .AddIdentityModule()
            .AddMediaModule()
            .AddContentModule()
            .AddFormsModule()
            .AddBakeryModule()
            .AddCookingTeacherModule()
            .AddShopModule()
            .AddStudioModule();

        services.Replace(ServiceDescriptor.Scoped<IClientIpHashProvider, HttpClientIpHashProvider>());

        services.AddLocalization();
        services.AddWebEncoders(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
        services.AddSingleton<IDateFormatter, JalaliDateFormatter>();
        services.AddExceptionHandler<ErrorPageExceptionHandler>();

        services.AddSingleton<ReadyState>();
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
    /// <param name="app">The app.</param>
    /// <param name="maxRequestBytes">What the largest form of the app needs, with room to spare.</param>
    public static void UseOrakDefaults(this WebApplication app, long maxRequestBytes)
    {
        app.WarnOfTestPayments();
        app.UseTrustedForwardedHeaders();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(o =>
        {
            // The static logger is left alone (AddOrakLogging), and it is the one used unless this one is named.
            o.Logger = app.Services.GetRequiredService<Serilog.ILogger>();

            // The link of an order is the key to it, and so is that of a viewing link, so they stay out of the log.
            o.GetMessageTemplateProperties = (context, path, elapsed, status) =>
            [
                new LogEventProperty("RequestMethod", new ScalarValue(context.Request.Method)),
                new LogEventProperty("RequestPath", new ScalarValue(LogRedaction.MaskSecretLinks(path))),
                new LogEventProperty("StatusCode", new ScalarValue(status)),
                new LogEventProperty("Elapsed", new ScalarValue(elapsed)),
            ];
            o.EnrichDiagnosticContext =
                (diagnostics, context) => diagnostics.Set("Host", context.Request.Host.Host);
        });
        app.UseHttpsOnly();
        app.UseMiddleware<RequestSizeLimit>(maxRequestBytes);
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
        app.MapMethods("/health/ready", [HttpMethods.Get, HttpMethods.Head], (HttpContext context, ReadyState state) => state.AskAsync(context));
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

    // A setting, because an app behind a proxy that is not in TrustedProxies sees only HTTP and would redirect for ever.
    private static void UseHttpsOnly(this WebApplication app)
    {
        if (app.Services.GetRequiredService<IOptions<SecurityOptions>>().Value.RequireHttps)
        {
            app.UseMiddleware<HttpsOnly>();
        }
        else if (app.Environment.IsProduction())
        {
            app.Logger.LogWarning("Security:RequireHttps is off: this app also answers plain HTTP, if it is bound to it");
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

                        // Without a new file the log would end for the day once somebody has filled this one.
                        rollOnFileSizeLimit: true,
                        fileSizeLimitBytes: LogFileBytes,
                        retainedFileCountLimit: LogFiles,
                        retainedFileTimeLimit: LogLifetime);

                if (builder.Environment.IsDevelopment())
                {
                    logger.WriteTo.Console(new MaskingTextFormatter());
                }
            },
            preserveStaticLogger: true);
    }
}
