using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Security;

namespace Orak.Web.Common;

/// <summary>The hash of the current request's client address; null outside a request.</summary>
internal sealed class HttpClientIpHashProvider(IHttpContextAccessor accessor, IOptions<SecurityOptions> options)
    : IClientIpHashProvider
{
    // The options are read only when there is an address: they are validated on first use, and an operator
    // command, which has no request, must not depend on the salt.
    public string? GetIpHash() => accessor.HttpContext?.Connection.RemoteIpAddress is { } address
        ? IpHash.Compute(options.Value.IpHashSalt, address)
        : null;
}
