using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// The signed-in user: of the circuit inside a Blazor circuit, which outlives its request, otherwise of the current
/// HTTP request. Nobody outside both, as in operator commands.
/// </summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor, CircuitUser circuit) : ICurrentUser
{
    private ClaimsPrincipal? Principal =>
        (circuit.Principal ?? accessor.HttpContext?.User) is { Identity.IsAuthenticated: true } principal
            ? principal
            : null;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
}
