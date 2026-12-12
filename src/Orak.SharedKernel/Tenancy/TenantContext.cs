namespace Orak.SharedKernel.Tenancy;

/// <summary>
/// One instance per DI scope. A scope serves exactly one tenant at a time, so switching to another
/// tenant without leaving the first one is rejected. Jobs that visit many tenants should use a new
/// DI scope per tenant, so that no tracked entity survives a switch.
/// </summary>
public sealed class TenantContext : ITenantContext, ITenantContextAccessor
{
    private TenantInfo? _resolved;
    private Guid? _scoped;

    public Guid? TenantId => _scoped ?? _resolved?.Id;

    public bool IsResolved => TenantId is not null;

    public TenantInfo? Tenant => _resolved;

    public void Set(TenantInfo tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        EnsureCanUse(tenant.Id);
        _resolved = tenant;
    }

    public IDisposable BeginScope(Guid tenantId)
    {
        EnsureCanUse(tenantId);
        var previous = _scoped;
        _scoped = tenantId;
        return new Scope(this, previous);
    }

    private void EnsureCanUse(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("A tenant id cannot be empty.", nameof(tenantId));
        }

        if (TenantId is { } current && current != tenantId)
        {
            throw new TenantIsolationException("Cannot switch tenants while another tenant is active.");
        }
    }

    private sealed class Scope(TenantContext owner, Guid? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                owner._scoped = previous;
                _disposed = true;
            }
        }
    }
}
