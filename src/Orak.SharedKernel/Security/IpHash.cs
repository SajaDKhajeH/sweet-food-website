using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Orak.SharedKernel.Security;

/// <summary>How a client address is stored: never as itself (SECURITY.md §9).</summary>
public static class IpHash
{
    public const int Length = 32;

    // The rest of an IPv6 address is chosen by the client itself.
    private const int NetworkBytes = 8;

    /// <summary>
    /// One address per client: a dual-stack socket reports IPv4 clients as IPv4-mapped IPv6, and a client with IPv6 has a
    /// whole /64 network, so that it could take another address for every request.
    /// </summary>
    public static IPAddress Normalize(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address;
        }

        var bytes = address.GetAddressBytes();
        bytes.AsSpan(NetworkBytes).Clear();
        return new IPAddress(bytes);
    }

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
