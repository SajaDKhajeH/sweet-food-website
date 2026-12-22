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
