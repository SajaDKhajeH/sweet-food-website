using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Orak.Modules.Platform.Domain;

/// <summary>The one spelling under which a host is stored and looked up (DOMAIN-MANAGEMENT.md §1).</summary>
internal static partial class HostName
{
    public const int MaxLength = 253;

    private static readonly IdnMapping Idn = new() { UseStd3AsciiRules = true };

    /// <returns>Lower-case punycode without port or trailing dot, or null if this cannot be a tenant's host.</returns>
    public static string? Normalize(string? input)
    {
        var host = Port().Replace(input?.Trim() ?? string.Empty, string.Empty);
        if (host.EndsWith('.'))
        {
            host = host[..^1];
        }

        try
        {
            // Throws on empty input, empty or overlong labels and characters a host cannot have.
            host = Idn.GetAscii(host).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }

        // GetAscii accepts one trailing dot, which would be a second spelling.
        return host.Length <= MaxLength && host.Contains('.') && !host.EndsWith('.') && !IPAddress.TryParse(host, out _) ? host : null;
    }

    [GeneratedRegex(@":[0-9]{1,5}\z")]
    private static partial Regex Port();
}
