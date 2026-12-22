using System.Text.RegularExpressions;

namespace Orak.SharedKernel.Text;

public static partial class LogRedaction
{
    /// <summary>Masks every Iranian mobile number in the text: <c>0912***4567</c>.</summary>
    public static string MaskMobiles(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Mobile().Replace(text, "${head}***${tail}");
    }

    /// <summary>Hides the secret in the address of an order: <c>/order/***</c>.</summary>
    public static string MaskOrderLink(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return OrderLink().Replace(path, "${head}***");
    }

    [GeneratedRegex("(?<head>/order/)[^/?]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OrderLink();

    // \d also matches Persian and Arabic digits. The look-arounds keep ids and hashes intact.
    [GeneratedRegex(@"(?<![0-9A-Za-z])(?<head>(?:\+98|0098|0)?[9\u06F9\u0669]\d{2})\d{3}(?<tail>\d{4})(?![0-9A-Za-z])")]
    private static partial Regex Mobile();
}
