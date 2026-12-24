using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Studio.Services;

/// <summary>What a new studio starts with: its settings. Everything else it writes itself, from the list on the dashboard.</summary>
internal sealed class StudioVerticalTemplate(OrakDbContext db) : IVerticalTemplate
{
    public Vertical Vertical => Vertical.Studio;

    public Task SeedAsync(CancellationToken cancellationToken)
    {
        db.Add(new StudioSettings());
        return Task.CompletedTask;
    }
}
