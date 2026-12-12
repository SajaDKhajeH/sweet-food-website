using System.Globalization;
using System.Text.Encodings.Web;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Security;
using Orak.Web.Common;

namespace Orak.Web.Cms;

/// <summary>Requests to the login page per client address and minute (SECURITY.md §6).</summary>
internal static class LoginRateLimit
{
    public const string Policy = "login";

    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRejectionAsync;
            options.AddPolicy(Policy, Partition);
        });

    private static RateLimitPartition<string> Partition(HttpContext context)
    {
        // Requests without an address share one budget rather than going unlimited.
        var key = context.Connection.RemoteIpAddress is { } address
            ? IpHash.Normalize(address).ToString()
            : "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>()
                .Value.LoginPerMinutePerIp,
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
        services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(LoginRateLimit))
            .LogWarning("Login request rejected by the rate limit");

        var title = encoder.Encode(localizer["Error.TooManyRequests.Title"]);
        var message = encoder.Encode(localizer["Error.TooManyRequests.Message"]);

        response.ContentType = "text/html; charset=utf-8";
        response.Headers.CacheControl = "no-store";
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            response.Headers.RetryAfter =
                Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        await response.WriteAsync(
            $"""
            <!DOCTYPE html>
            <html lang="fa" dir="rtl">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{title}</title><link rel="stylesheet" href="/css/site.css"></head>
            <body><main class="container"><h1>{title}</h1><p>{message}</p></main></body>
            </html>
            """,
            ct);
    }
}
