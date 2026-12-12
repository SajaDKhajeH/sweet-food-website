using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Platform.Domain;

/// <summary>
/// A tenant slug becomes a DNS label of the platform domain. Unlike content slugs it is never
/// transliterated or repaired: the operator chooses the address.
/// </summary>
internal static partial class TenantSlug
{
    /// <summary>The DNS limit of one label.</summary>
    public const int MaxLength = 63;

    // ADR-0003.
    private static readonly FrozenSet<string> Reserved = new[]
    {
        "www", "cms", "admin", "api", "app", "static", "media", "cdn",
        "mail", "ftp", "status", "docs", "help", "support", "orak",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <returns>The normalized slug, or why it cannot be used.</returns>
    public static Result<string> Validate(string? input)
    {
        var slug = PersianText.Normalize(input).ToLowerInvariant();

        // "xn--" announces a punycode label, which would be displayed as different characters.
        if (!DnsLabel().IsMatch(slug) || slug.StartsWith("xn--", StringComparison.Ordinal))
        {
            return Result.Failure<string>(PlatformErrors.SlugInvalid);
        }

        return Reserved.Contains(slug)
            ? Result.Failure<string>(PlatformErrors.SlugReserved)
            : Result.Success(slug);
    }

    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\z")]
    private static partial Regex DnsLabel();
}
