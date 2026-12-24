using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Automation;

/// <summary>
/// Keeps where customers of the current studio book their appointments, as its automation system says. The site reads
/// what is kept, so its button goes on working while that system is away.
/// </summary>
internal sealed class BookingAddressReader(
    OrakDbContext db,
    ITenantContext tenantContext,
    IAutomationSystem system,
    IDataProtectionProvider protection,
    IOptions<StudioOptions> options,
    ICacheInvalidationPublisher cache)
{
    public async Task RunAsync(CancellationToken ct)
    {
        if (options.Value.AutomationAddress is null)
        {
            return;
        }

        db.ChangeTracker.Clear();
        var settings = await db.Set<StudioSettings>().SingleOrDefaultAsync(s => s.AutomationKeyProtected != null, ct);
        if (settings is null
            || AutomationKey.Read(protection, tenantContext.TenantId!.Value, settings.AutomationKeyProtected) is not { } key
            || await system.GetBookingAsync(key, ct) is not { IsKnown: true } answer
            || (settings.IsBookingFromSystem && settings.SystemBookingAddress == answer.Address))
        {
            return;
        }

        settings.SystemSaysBookingIsAt(answer.Address);
        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The owner saved meanwhile, perhaps with another key. The next run asks again.
            db.ChangeTracker.Clear();
        }
    }
}
