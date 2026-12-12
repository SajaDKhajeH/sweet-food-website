namespace Orak.SharedKernel.Tenancy;

/// <summary>Used only by host resolution and authentication to establish the request's tenant.</summary>
public interface ITenantContextAccessor
{
    void Set(TenantInfo tenant);
}
