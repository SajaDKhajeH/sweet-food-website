using Orak.Web.Common;

namespace Orak.Web.Cms;

/// <summary>Requests to the login page per client address and minute (SECURITY.md §6).</summary>
internal static class LoginRateLimit
{
    public const string Policy = "login";

    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services) =>
        services.AddOrakRateLimiter(options =>
            options.AddPolicy(Policy, context =>
                RateLimitExtensions.PerMinute(context, Policy, limits => limits.LoginPerMinutePerIp)));
}
