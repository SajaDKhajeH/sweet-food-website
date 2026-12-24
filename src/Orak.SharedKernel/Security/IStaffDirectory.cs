namespace Orak.SharedKernel.Security;

/// <summary>The people of the current tenant that work can be given to.</summary>
public interface IStaffDirectory
{
    /// <returns>Those who can sign in, by name.</returns>
    Task<IReadOnlyList<StaffMember>> ListAsync(CancellationToken ct);
}
