using Orak.SharedKernel.Tenancy;

namespace Orak.SharedKernel.Verticals;

/// <summary>
/// Starter content of a vertical, implemented by the module that owns it and found through DI, so that
/// provisioning references no vertical module (ARCHITECTURE.md §3.1).
/// </summary>
public interface IVerticalTemplate
{
    Vertical Vertical { get; }

    /// <summary>
    /// Adds the starter content of the tenant in the current <see cref="ITenantContext"/> to the scope's
    /// <c>OrakDbContext</c>. Provisioning owns the transaction and commits: an implementation neither commits nor
    /// opens one, and throws to roll everything back.
    /// </summary>
    Task SeedAsync(CancellationToken cancellationToken);
}
