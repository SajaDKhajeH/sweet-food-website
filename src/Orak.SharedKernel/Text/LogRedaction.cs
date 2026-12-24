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

    /// <summary>Hides the secret in the address of an order or a viewing link: <c>/order/***</c>, <c>/v/***</c>.</summary>
    public static string MaskSecretLinks(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return SecretLink().Replace(path, "${head}***");
    }

    [GeneratedRegex("(?<head>/(?:order|v)/)[^/?]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretLink();

    // \d also matches Persian and Arabic digits. The look-arounds keep ids and hashes intact.
    [GeneratedRegex(@"(?<![0-9A-Za-z])(?<head>(?:\+98|0098|0)?[9\u06F9\u0669]\d{2})\d{3}(?<tail>\d{4})(?![0-9A-Za-z])")]
    private static partial Regex Mobile();
}
