using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Studio.Services;

/// <summary>Writes a new request down, wherever it came from. Performs no authorization.</summary>
public sealed class StudioRequestWriter(OrakDbContext db, IOptions<StudioOptions> options, TimeProvider clock)
{
    private const string CodePrefix = "ST";
    private const int MaxTries = 5;

    /// <param name="formId">The same form counts once, also when it is sent twice at the same moment.</param>
    /// <param name="source">How it came.</param>
    /// <param name="values">Validated.</param>
    /// <param name="ipHash">Of the visitor.</param>
    /// <param name="complete">Stages what belongs to it in the same unit of work.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Its id and code.</returns>
    internal async Task<(Guid Id, string Code)> AddAsync(
        Guid formId,
        StudioRequestSource source,
        StudioRequestValues values,
        string? ipHash,
        Func<StudioRequest, Task> complete,
        CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();
            if (await FindAsync(formId, ct) is { } known)
            {
                return known;
            }

            var now = clock.GetUtcNow();
            var request = new StudioRequest(
                formId, ReferenceCode.Create(CodePrefix, TehranTime.DayOf(now)), source, values, ipHash, AutomationState.NotSent);
            if (options.Value.AutomationAddress is not null && await db.Set<StudioSettings>().AnyAsync(s => s.SendsToAutomation, ct))
            {
                request.QueueForAutomation(now);
            }

            db.Add(request);
            await complete(request);
            try
            {
                await db.SaveChangesAsync(ct);
                return (request.Id, request.ReferenceCode);
            }
            catch (DbUpdateException) when (attempt < MaxTries)
            {
                // The same form at the same moment, or a code that exists already.
            }
        }
    }

    private async Task<(Guid Id, string Code)?> FindAsync(Guid formId, CancellationToken ct) =>
        await db.Set<StudioRequest>().Where(r => r.FormId == formId).Select(r => new { r.Id, r.ReferenceCode })
            .SingleOrDefaultAsync(ct) is { } known
            ? (known.Id, known.ReferenceCode)
            : null;
}
