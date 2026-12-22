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
    public static IServiceCollection AddOrakRateLimiter(this IServiceCollection services, Action<RateLimiterOptions> configure) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRejectionAsync;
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

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken ct)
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
            localizer["Error.TooManyRequests.Title"],
            [encoder.Encode(localizer["Error.TooManyRequests.Message"])],
            ct);
    }
}
