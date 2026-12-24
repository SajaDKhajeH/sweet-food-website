using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Studio.Automation;

/// <summary>Asks the automation systems of the studios where appointments are booked.</summary>
public sealed class BookingAddressRefresh(IServiceScopeFactory scopes, ILogger<BookingAddressRefresh> logger)
{
    public async Task RunAsync(CancellationToken ct)
    {
        IReadOnlyList<Guid> studios;
        await using (var scope = scopes.CreateAsyncScope())
        {
            studios = await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListAsync(VerticalModule.Studio, ct);
        }

        foreach (var studio in studios)
        {
            await RunAsync(studio, ct);
        }
    }

    /// <summary>For one studio. Whatever fails is logged and left to the next run.</summary>
    internal async Task RunAsync(Guid studio, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            using var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(studio);
            await scope.ServiceProvider.GetRequiredService<BookingAddressReader>().RunAsync(ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogError(e, "The booking address of tenant {TenantId} could not be refreshed", studio);
        }
    }
}
