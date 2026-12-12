using System.Text;

namespace Orak.SharedKernel.Text;

public static class PersianText
{
    private const char PersianZero = '\u06F0';
    private const char ArabicZero = '\u0660';
    private const char ArabicYeh = '\u064A';
    private const char PersianYeh = '\u06CC';
    private const char ArabicKaf = '\u0643';
    private const char PersianKaf = '\u06A9';

    /// <summary>Converts Persian and Arabic-Indic digits to ASCII digits.</summary>
    public static string ToAsciiDigits(string? input) => Map(input, static c => c switch
    {
        >= PersianZero and <= (char)(PersianZero + 9) => (char)('0' + (c - PersianZero)),
        >= ArabicZero and <= (char)(ArabicZero + 9) => (char)('0' + (c - ArabicZero)),
        _ => c,
    });

    /// <summary>
    /// The standard input normalization: ASCII digits, Persian yeh/kaf, NFC and trimmed.
    /// ZWNJ is preserved.
    /// </summary>
    public static string Normalize(string? input) => Map(ToAsciiDigits(input), static c => c switch
    {
        ArabicYeh => PersianYeh,
        ArabicKaf => PersianKaf,
        _ => c,
    }).Normalize(NormalizationForm.FormC).Trim();

    private static string Map(string? input, Func<char, char> map) =>
        string.IsNullOrEmpty(input)
            ? string.Empty
            : string.Create(input.Length, (input, map), static (span, state) =>
            {
                for (var i = 0; i < span.Length; i++)
                {
                    span[i] = state.map(state.input[i]);
                }
            });
}
