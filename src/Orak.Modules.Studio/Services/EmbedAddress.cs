using System.Text.RegularExpressions;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Studio.Services;

/// <summary>The address of a player at a video service.</summary>
public static partial class EmbedAddress
{
    /// <summary>Stands in an address where the service wants the number for its own watermark.</summary>
    public const string MobilePlaceholder = "{mobile}";

    /// <summary>Takes the address itself or the piece of HTML with a frame that such services give away.</summary>
    /// <param name="typed">Normalized.</param>
    /// <param name="hosts">Allowed, with everything below them.</param>
    /// <returns>Null unless it is a page of one of the hosts.</returns>
    internal static string? Read(string? typed, IEnumerable<string> hosts)
    {
        if (typed is null)
        {
            return null;
        }

        var address = FrameSource().Match(typed) is { Success: true } frame
            ? System.Net.WebUtility.HtmlDecode(frame.Groups["address"].Value)
            : typed;
        return address.Length <= StudioText.AddressMaxLength
            && WebAddress.IsHttps(address)
            && Uri.TryCreate(For(address, "0"), UriKind.Absolute, out var parsed)
            && parsed.IsDefaultPort
            && hosts.Any(h => parsed.IdnHost.Equals(h, StringComparison.OrdinalIgnoreCase)
                || parsed.IdnHost.EndsWith("." + h, StringComparison.OrdinalIgnoreCase))
                ? address
                : null;
    }

    /// <param name="address">As stored.</param>
    /// <param name="mobile">Of whoever watches; empty for a visitor nobody knows.</param>
    internal static string For(string address, string mobile) =>
        address.Replace(MobilePlaceholder, Uri.EscapeDataString(mobile), StringComparison.Ordinal);

    [GeneratedRegex("""<iframe\b[^>]*\ssrc\s*=\s*["'](?<address>[^"']+)["']""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FrameSource();
}
