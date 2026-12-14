using System.Security.Claims;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// The user of a Blazor circuit, whose DI scope outlives the request that opened it. Set by
/// <see cref="CircuitSession"/> only; it has no dependencies, because <see cref="HttpCurrentUser"/> needs it.
/// </summary>
public sealed class CircuitUser
{
    /// <summary>Null outside a circuit; an anonymous principal once the circuit's session is refused.</summary>
    public ClaimsPrincipal? Principal { get; internal set; }
}
