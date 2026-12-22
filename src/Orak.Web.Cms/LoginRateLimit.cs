using Orak.Web.Common;

namespace Orak.Web.Cms;

/// <summary>
/// Requests to the login page and to the page for a forgotten password per client address and minute, counted apart
/// (SECURITY.md §6). How many codes are sent is limited by the service.
/// </summary>
internal static class LoginRateLimit
{
    public const string Policy = "login";
    public const string ResetPolicy = "password-reset";

    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services) =>
        services.AddOrakRateLimiter(options =>
        {
            foreach (var policy in new[] { Policy, ResetPolicy })
            {
                options.AddPolicy(policy, context =>
                    RateLimitExtensions.PerMinute(context, policy, limits => limits.LoginPerMinutePerIp));
            }
        });
}
