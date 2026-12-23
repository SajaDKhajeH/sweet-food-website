using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Discounts;

/// <summary>How a code is written (R-15).</summary>
public static partial class DiscountCode
{
    public const int MinLength = 3;
    public const int MaxLength = 20;

    // Without letters and digits that look alike.
    private const string Readable = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CreatedLength = 6;

    /// <returns>As it is stored: upper case, Latin digits, no spaces. It may still not be a code.</returns>
    public static string Normalize(string? text) => Space().Replace(PersianText.Normalize(text), string.Empty).ToUpperInvariant();

    /// <param name="code">From <see cref="Normalize"/>.</param>
    public static bool IsValid(string code) => Pattern().IsMatch(code);

    public static string Create() => RandomNumberGenerator.GetString(Readable, CreatedLength);

    [GeneratedRegex(@"\A[A-Z0-9][A-Z0-9-]{1,18}[A-Z0-9]\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    [GeneratedRegex(@"[\s\u200C]+", RegexOptions.CultureInvariant)]
    private static partial Regex Space();
}
