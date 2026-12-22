using System.Globalization;
using System.Security.Cryptography;

namespace Orak.SharedKernel.Text;

/// <summary>
/// A code that people read out on the phone: a prefix for the kind, the day and four characters, such as
/// <c>SH-261222-4F7Q</c>. It is not a secret, and only a unique index makes it unique.
/// </summary>
public static class ReferenceCode
{
    public const int MaxLength = 20;

    // Without 0, 1, I, L and O, which are taken for each other.
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    private const int RandomLength = 4;

    /// <param name="prefix">Two capital letters.</param>
    /// <param name="day">Of the event, where it happened.</param>
    public static string Create(string prefix, DateOnly day) => string.Create(
        CultureInfo.InvariantCulture, $"{prefix}-{day:yyMMdd}-{RandomNumberGenerator.GetString(Alphabet, RandomLength)}");
}
