using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Studio.Automation;

/// <summary>Hands waiting requests over to the automation systems of the studios.</summary>
public sealed class AutomationDispatcher(
    IServiceScopeFactory scopes, IOptions<StudioOptions> options, TimeProvider clock, ILogger<AutomationDispatcher> logger)
{
    private const int MaxPerRun = 20;

    /// <summary>After each failure; then it is given up.</summary>
    private static readonly TimeSpan[] Waits =
    [
        TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30),
        TimeSpan.FromHours(2), TimeSpan.FromHours(8), TimeSpan.FromHours(24),
    ];

    public async Task RunAsync(CancellationToken ct)
    {
        if (options.Value.AutomationAddress is null)
        {
            return;
        }

        IReadOnlyList<Guid> studios;
        await using (var scope = scopes.CreateAsyncScope())
        {
            studios = await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListAsync(VerticalModule.Studio, ct);
        }

        foreach (var studio in studios)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                using var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(studio);
                await RunAsync(scope.ServiceProvider, studio, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "Requests of tenant {TenantId} could not be handed over", studio);
            }
        }
    }

    private async Task RunAsync(IServiceProvider services, Guid studio, CancellationToken ct)
    {
        var db = services.GetRequiredService<OrakDbContext>();
        var now = clock.GetUtcNow();
        var ids = await db.Set<StudioRequest>().Where(r => r.AutomationNextAt <= now)
            .OrderBy(r => r.AutomationNextAt).Take(MaxPerRun).Select(r => r.Id).ToListAsync(ct);
        if (ids.Count == 0)
        {
            return;
        }

        var settings = await db.Set<StudioSettings>().AsNoTracking()
            .Select(s => new { s.SendsToAutomation, s.AutomationKeyProtected }).SingleOrDefaultAsync(ct);
        var key = settings?.SendsToAutomation == true
            ? AutomationKey.Read(services.GetRequiredService<IDataProtectionProvider>(), studio, settings.AutomationKeyProtected)
            : null;
        var system = services.GetRequiredService<IAutomationSystem>();
        foreach (var id in ids)
        {
            var request = await db.Set<StudioRequest>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
            if (request is null)
            {
                continue;
            }

            // Without a key every one fails, and the staff sees that on the request.
            var answer = key is null ? new AutomationAnswer(IsTaken: false) : await system.SendAsync(key, Describe(request), ct);
            await SaveAsync(db, id, answer, ct);
            if (!answer.IsTaken)
            {
                // It is probably away; the others wait for their next turn.
                break;
            }
        }
    }

    private async Task SaveAsync(OrakDbContext db, Guid id, AutomationAnswer answer, CancellationToken ct)
    {
        // The staff may change the request meanwhile; what came out of the call has to be kept all the same.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            db.ChangeTracker.Clear();
            if (await db.Set<StudioRequest>().SingleOrDefaultAsync(r => r.Id == id, ct) is not { } request)
            {
                return;
            }

            if (answer.IsTaken)
            {
                request.AutomationTook(answer.Reference);
            }
            else
            {
                request.AutomationFailed(request.AutomationAttempts < Waits.Length ? clock.GetUtcNow() + Waits[request.AutomationAttempts] : null);
            }

            try
            {
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateConcurrencyException)
            {
                // Once more with what is there now.
            }
        }
    }

    private static AutomationLead Describe(StudioRequest request) => new(
        request.Id,
        request.ReferenceCode,
        request.Kind.ToString(),
        request.Source.ToString(),
        request.FullName,
        request.Mobile,
        request.OfferingTitle,
        request.EventText,
        request.City,
        request.Message,
        request.CreatedAt);
}
