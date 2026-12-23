namespace Orak.SharedKernel.Security;

/// <summary>What the staff of the current tenant is called, for texts about who did something.</summary>
public interface IStaffNames
{
    /// <returns>The display names of those accounts that belong to the tenant.</returns>
    Task<IReadOnlyDictionary<Guid, string>> FindAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct);
}
