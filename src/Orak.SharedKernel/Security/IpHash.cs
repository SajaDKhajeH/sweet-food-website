using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Orak.SharedKernel.Security;

/// <summary>How a client address is stored: never as itself (SECURITY.md §9).</summary>
public static class IpHash
{
    public const int Length = 32;

    /// <summary>One spelling per client: a dual-stack socket reports IPv4 clients as IPv4-mapped IPv6.</summary>
    public static IPAddress Normalize(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    /// <returns>HMAC-SHA256 of the address under the salt, as lowercase hex cut to <see cref="Length"/>.</returns>
    public static string Compute(string salt, IPAddress address)
    {
        // Without a secret key the few IPv4 addresses could all be tried against a stored hash.
        ArgumentException.ThrowIfNullOrWhiteSpace(salt);

        var hash = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(salt),
            Encoding.UTF8.GetBytes(Normalize(address).ToString()));
        return Convert.ToHexStringLower(hash)[..Length];
    }
}
