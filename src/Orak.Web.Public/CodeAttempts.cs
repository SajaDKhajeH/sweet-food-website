using System.Threading.RateLimiting;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>
/// Counts the discount codes somebody types (SECURITY.md §6). Not a policy of an address: the same forms change quantities
/// and place orders, and only the form tells whether there is a code in it.
/// </summary>
internal sealed class CodeAttempts : IDisposable
{
    private readonly PartitionedRateLimiter<HttpContext> _limiter = PartitionedRateLimiter.Create<HttpContext, string>(
        context => RateLimitExtensions.PerMinute(context, "code", limits => limits.CodePerMinutePerIp));

    /// <returns>False when this address has typed too many in the last minute.</returns>
    public bool Take(HttpContext context)
    {
        using var lease = _limiter.AttemptAcquire(context);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
