namespace Orak.SharedKernel.Tenancy;

/// <summary>
/// Marks a tenant-owned entity. Declare the property as <c>{ get; private set; }</c>:
/// only the persistence layer may set it.
/// </summary>
public interface ITenantOwned
{
    Guid TenantId { get; }
}
