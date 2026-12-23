namespace Orak.SharedKernel.Caching;

/// <summary>
/// Remembers for a while what the public site reads of the current tenant for nearly every page (ADR-0022). It is
/// forgotten when the tenant is told to be out of date (<see cref="ICacheInvalidationPublisher"/>). The CMS always reads.
/// </summary>
/// <remarks>
/// Only for what every visitor of a site may see, and never for what decides about money, stock or access: a cart, a
/// checkout, an order, a payment and a sign-in read the database each time.
/// </remarks>
public interface ITenantCache
{
    /// <param name="name">What it is, unique within a tenant. The tenant is added here and never comes from the caller.</param>
    /// <param name="read">
    /// Reads it from the database. The result is shared by requests, so nobody may change it, and it has to survive being
    /// written as JSON. Null is not remembered: visitors can ask for any number of things that do not exist.
    /// </param>
    /// <param name="ct">Cancels the operation.</param>
    Task<T> GetOrReadAsync<T>(string name, Func<CancellationToken, Task<T>> read, CancellationToken ct);
}
