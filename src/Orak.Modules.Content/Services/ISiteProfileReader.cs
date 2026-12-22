namespace Orak.Modules.Content.Services;

public interface ISiteProfileReader
{
    /// <summary>The profile of the current tenant; just its name if it has no settings yet.</summary>
    Task<SiteProfile> GetAsync(CancellationToken ct);
}
