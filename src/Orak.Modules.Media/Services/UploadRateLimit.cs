using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;

namespace Orak.Modules.Media.Services;

/// <summary>
/// Uploads per user and minute (SECURITY.md §6). It lives here because an upload in the CMS arrives through the
/// circuit, where the request pipeline sees nothing to count.
/// </summary>
internal sealed class UploadRateLimit(IOptions<RateLimitOptions> options) : IDisposable
{
    private readonly PartitionedRateLimiter<Guid> _limiter = PartitionedRateLimiter.Create<Guid, Guid>(userId =>
        RateLimitPartition.GetFixedWindowLimiter(userId, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = options.Value.UploadsPerMinutePerUser,
            Window = TimeSpan.FromMinutes(1),
        }));

    public bool TryUse(Guid userId)
    {
        using var lease = _limiter.AttemptAcquire(userId);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
