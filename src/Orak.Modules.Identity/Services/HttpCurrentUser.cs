using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// The signed-in user of the current HTTP request; nobody outside a request, as in operator commands.
/// Not reliable inside Blazor circuits, which outlive the request: F-IDN-05 establishes the user there.
/// </summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } principal ? principal : null;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
}
