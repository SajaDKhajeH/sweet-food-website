using System.Globalization;
using System.Text.Encodings.Web;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Security;

namespace Orak.Web.Common;

/// <summary>What the rate limits of both apps share (SECURITY.md §6).</summary>
internal static class RateLimitExtensions
{
    /// <summary>A refused request gets 429 with a Persian page.</summary>
    /// <param name="services">Gets the limiter.</param>
    /// <param name="configure">Sets the limits.</param>
    /// <param name="page">What the app adds to that page.</param>
    public static IServiceCollection AddOrakRateLimiter(
        this IServiceCollection services, Action<RateLimiterOptions> configure, RejectionPage? page = null) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, ct) => WriteRejectionAsync(context, page, ct);
            configure(options);
        });

    /// <summary>A budget per client address for every minute.</summary>
    /// <param name="context">The request.</param>
    /// <param name="budget">Keeps budgets of one limiter apart.</param>
    /// <param name="limit">The number of requests.</param>
    public static RateLimitPartition<string> PerMinute(HttpContext context, string budget, Func<RateLimitOptions, int> limit)
    {
        // Requests without an address share one budget rather than going unlimited.
        var address = context.Connection.RemoteIpAddress is { } remote ? IpHash.Normalize(remote).ToString() : "unknown";

        return RateLimitPartition.GetFixedWindowLimiter($"{budget} {address}", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit(context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, RejectionPage? page, CancellationToken ct)
    {
        var response = context.HttpContext.Response;
        var services = context.HttpContext.RequestServices;
        var localizer = services.GetRequiredService<IStringLocalizer<SharedResource>>();
        var encoder = services.GetRequiredService<HtmlEncoder>();

        // Neither the address nor anything typed: the log holds no PII.
        services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(RateLimitExtensions))
            .LogWarning("Request rejected by the rate limit");

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            response.Headers.RetryAfter =
                Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        await PlainPage.WriteAsync(
            response,
            encoder,
            new PlainPageContent(
                localizer["Error.TooManyRequests.Title"],
                localizer["Error.TooManyRequests.Plate"],
                PlateStyle: null,
                [encoder.Encode(localizer["Error.TooManyRequests.Message"])])
            {
                Links = page?.Links(context.HttpContext.Request, localizer) ?? [],
                Stylesheets = page?.Stylesheets ?? [],
            },
            ct);
    }
}
