using System.Security.Cryptography;

namespace Orak.Modules.Identity.Services;

/// <summary>A password that is read aloud or copied by hand once, then replaced by its user (SECURITY.md §2).</summary>
internal static class TemporaryPassword
{
    // Without 0/o, 1/l/i, which look or sound alike. 31 characters, so 14 of them carry about 69 bits.
    private const string Alphabet = "abcdefghjkmnpqrstuvwxyz23456789";
    private const int Length = 14;

    public static string Create() => RandomNumberGenerator.GetString(Alphabet, Length);
}
