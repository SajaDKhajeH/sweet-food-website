using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Orak.Modules.Identity.Services;

namespace Orak.Web.Cms;

/// <summary>
/// Ties a circuit to <see cref="CircuitSession"/>: once the session is over, nothing the browser sends is processed
/// and it is sent to the login page.
/// </summary>
internal sealed class TenantCircuitHandler(
    CircuitSession session,
    AuthenticationStateProvider authentication,
    NavigationManager navigation) : CircuitHandler
{
    private bool _leaving;

    public override async Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        if (!await session.StartAsync(await UserAsync(), cancellationToken))
        {
            Leave();
        }
    }

    public override async Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        // A new connection gets the redirect again, should the one before have been lost with the old one.
        _leaving = false;
        if (!await session.VerifyAsync(await UserAsync(), cancellationToken))
        {
            Leave();
        }
    }

    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
        Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            if (await session.EnsureValidAsync(await UserAsync(), CancellationToken.None))
            {
                await next(context);
            }
            else
            {
                Leave();
            }
        };

    private async Task<ClaimsPrincipal> UserAsync() => (await authentication.GetAuthenticationStateAsync()).User;

    // Once: the navigation's own reply from the browser is refused too and would otherwise ask for it again.
    private void Leave()
    {
        if (!_leaving)
        {
            _leaving = true;
            navigation.NavigateTo("/account/login", forceLoad: true);
        }
    }
}
