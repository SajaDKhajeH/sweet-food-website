namespace Orak.SharedKernel.Security;

/// <summary>An account of the CMS of a tenant.</summary>
/// <param name="Mobile">Canonical; for messages to them, never for the site.</param>
public sealed record StaffMember(Guid Id, string Name, string Mobile)
{
    /// <summary>The number stays out of logs.</summary>
    public override string ToString() => $"{nameof(StaffMember)} {Id}";
}
