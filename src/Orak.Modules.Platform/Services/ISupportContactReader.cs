namespace Orak.Modules.Platform.Services;

public interface ISupportContactReader
{
    /// <returns>Null as long as the SuperAdmin has entered neither way.</returns>
    Task<SupportContact?> FindAsync(CancellationToken ct);
}
