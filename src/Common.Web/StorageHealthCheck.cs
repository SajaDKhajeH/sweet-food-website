using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;

namespace Orak.Web.Common;

/// <summary>The media root must be writable (the Public app only needs to read it).</summary>
internal sealed class StorageHealthCheck(IOptions<StorageOptions> options, IHostEnvironment environment, bool requireWrite)
    : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var root = Path.GetFullPath(options.Value.Root, environment.ContentRootPath);
        try
        {
            if (!requireWrite)
            {
                return Directory.Exists(root)
                    ? HealthCheckResult.Healthy()
                    : HealthCheckResult.Unhealthy("Storage root does not exist.");
            }

            Directory.CreateDirectory(root);
            var probe = Path.Combine(root, $".health-{Guid.NewGuid():N}");
            await File.WriteAllBytesAsync(probe, [], cancellationToken);
            File.Delete(probe);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return HealthCheckResult.Unhealthy("Storage root is not writable.", ex);
        }
    }
}
