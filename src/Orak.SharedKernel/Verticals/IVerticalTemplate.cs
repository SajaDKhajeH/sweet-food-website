using Orak.SharedKernel.Tenancy;

namespace Orak.SharedKernel.Verticals;

/// <summary>
/// Starter content of the verticals that have a module, implemented by that module and found through DI, so that
/// provisioning references no vertical module (ARCHITECTURE.md §3.1).
/// </summary>
public interface IVerticalTemplate
{
    VerticalModule Module { get; }

    /// <summary>
    /// Adds the starter content of the tenant in the current <see cref="ITenantContext"/> to the scope's
    /// <c>OrakDbContext</c>. Provisioning owns the transaction and commits: an implementation neither commits nor
    /// opens one, and throws to roll everything back.
    /// </summary>
    /// <param name="vertical">The one of the new tenant; it has <see cref="Module"/>.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task SeedAsync(VerticalDefinition vertical, CancellationToken cancellationToken);
}
