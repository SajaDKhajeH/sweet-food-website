using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Seeding;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

/// <summary>The one plan there is until plans are decided (Q-01).</summary>
internal sealed class PlanSeeder(OrakDbContext db, IPlatformOperationScope platformScope) : IDataSeeder
{
    public const string TrialCode = "Trial";

    // The keys of BUSINESS-MODEL.md §2, all of them: a missing key is an error. The values are placeholders.
    private static readonly Dictionary<string, object> Limits = new()
    {
        ["maxPages"] = 100,
        ["maxMediaStorageMb"] = 5_000,
        ["maxProducts"] = 1_000,
        ["maxCourses"] = 100,
        ["maxBranches"] = 20,
        ["maxUsers"] = 20,
        ["customDomainAllowed"] = true,
        ["maxCustomDomains"] = 5,
        ["maxSubmissionsPerMonth"] = 10_000,
        ["maxSmsPerMonth"] = 1_000,
        ["removeBranding"] = false,
    };

    public async Task SeedAsync(CancellationToken ct)
    {
        // An existing plan is left as it is: its values may have been changed since.
        if (await db.Set<Plan>().AnyAsync(p => p.Code == TrialCode, ct))
        {
            return;
        }

        using var platform = platformScope.Begin();
        db.Add(Plan.Create(TrialCode, TrialCode, JsonSerializer.Serialize(Limits)));
        await db.SaveChangesAsync(ct);
    }
}
