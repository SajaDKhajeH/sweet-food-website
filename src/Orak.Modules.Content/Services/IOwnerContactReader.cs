namespace Orak.Modules.Content.Services;

/// <summary>Whom to tell about new orders and requests.</summary>
public interface IOwnerContactReader
{
    /// <returns>Null while the current tenant has no settings.</returns>
    Task<OwnerContact?> FindAsync(CancellationToken ct);
}
