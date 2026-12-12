namespace Orak.SharedKernel.Tenancy;

public interface ITenantContext
{
    Guid? TenantId { get; }

    bool IsResolved { get; }

    /// <summary>Details of the resolved tenant; <c>null</c> inside a bare job/support scope.</summary>
    TenantInfo? Tenant { get; }

    /// <summary>Opens an explicit tenant scope for background jobs and support access.</summary>
    /// <exception cref="TenantIsolationException">A different tenant is already active.</exception>
    IDisposable BeginScope(Guid tenantId);
}
