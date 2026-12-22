using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Security;

namespace Orak.Web.Cms;

/// <summary>
/// Refuses a SuperAdmin who comes from an address that is not on <see cref="SecurityOptions.SuperAdminAddresses"/>
/// (F-PLT-02), circuits included. It follows the account rather than the path, so no route can be forgotten. The
/// account pages stay open, so that such a session can be left.
/// </summary>
internal sealed class SuperAdminAddressGate(
    RequestDelegate next, IOptions<SecurityOptions> options, ILogger<SuperAdminAddressGate> logger)
{
    private readonly IPNetwork[] _allowed = [.. options.Value.SuperAdminAddresses.Select(Parse)];

    public Task InvokeAsync(HttpContext context)
    {
        if (_allowed.Length == 0
            || !context.User.IsInRole(Roles.SuperAdmin)
            || context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null
            || context.GetEndpoint()?.Metadata.GetMetadata<AllowBeforePasswordChangeAttribute>() is not null
            || IsAllowed(context.Connection.RemoteIpAddress))
        {
            return next(context);
        }

        // As any page the user may not see. SECURITY.md §10; the address itself is not logged.
        logger.LogWarning(
            "SuperAdmin {UserId} refused: the address is not allowed",
            context.User.FindFirstValue(ClaimTypes.NameIdentifier));
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }

    private bool IsAllowed(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        var plain = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return _allowed.Any(network => network.Contains(plain));
    }

    private static IPNetwork Parse(string entry) =>
        IPAddress.TryParse(entry, out var address)
            ? new IPNetwork(address, address.GetAddressBytes().Length * 8)
            : IPNetwork.Parse(entry);
}
