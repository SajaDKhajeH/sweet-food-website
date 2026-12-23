using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Orak.Web.Common;

/// <summary>
/// The answer of <c>/health/ready</c>, kept for some seconds: anybody may ask, and each check opens the database and, in
/// the CMS, writes a file.
/// </summary>
internal sealed class ReadyState(HealthCheckService checks, TimeProvider clock) : IDisposable
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _one = new(1);

    private volatile Answer? _last;

    public async Task<IResult> AskAsync(HttpContext context)
    {
        var status = await FindAsync(context.RequestAborted);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Text(
            status.ToString(),
            statusCode: status == HealthStatus.Unhealthy ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status200OK);
    }

    public void Dispose() => _one.Dispose();

    private async Task<HealthStatus> FindAsync(CancellationToken ct)
    {
        if (_last is { } known && !IsOld(known))
        {
            return known.Status;
        }

        await _one.WaitAsync(ct);
        try
        {
            var last = _last;
            if (last is null || IsOld(last))
            {
                // For everybody who waits, so it does not end with the one who asked first.
                var report = await checks.CheckHealthAsync(c => c.Tags.Contains(OrakHostExtensions.ReadyTag), CancellationToken.None);
                _last = last = new Answer(report.Status, clock.GetTimestamp());
            }

            return last.Status;
        }
        finally
        {
            _one.Release();
        }
    }

    private bool IsOld(Answer answer) => clock.GetElapsedTime(answer.At) >= Lifetime;

    private sealed record Answer(HealthStatus Status, long At);
}
