using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>
/// Requests per client address and minute (SECURITY.md §6). Images have a budget of their own, because one page has many.
/// </summary>
internal static class PublicRateLimit
{
    public const string Checkout = "checkout";

    private const string Media = "/media";
    private const string Health = "/health";

    public static IServiceCollection AddPublicRateLimit(this IServiceCollection services) =>
        services.AddOrakRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(Partition);

            // Looking at the form is an ordinary page view.
            options.AddPolicy(Checkout, context => HttpMethods.IsPost(context.Request.Method)
                ? RateLimitExtensions.PerMinute(context, Checkout, limits => limits.CheckoutPerMinutePerIp)
                : RateLimitPartition.GetNoLimiter(string.Empty));
        });

    private static RateLimitPartition<string> Partition(HttpContext context)
    {
        var path = context.Request.Path;
        return path.StartsWithSegments(Health) ? RateLimitPartition.GetNoLimiter(Health)
            : path.StartsWithSegments(Media) ? RateLimitExtensions.PerMinute(context, Media, limits => limits.MediaPerMinutePerIp)
            : RateLimitExtensions.PerMinute(context, "/", limits => limits.DefaultPerMinutePerIp);
    }
}
