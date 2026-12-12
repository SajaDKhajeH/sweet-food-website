using System.Globalization;

namespace Orak.SharedKernel.Text;

/// <summary>Display only: storage, URLs and APIs always keep ASCII digits.</summary>
public static class FaDigits
{
    public static string ToPersian(string? input) =>
        string.IsNullOrEmpty(input)
            ? string.Empty
            : string.Create(input.Length, input, static (span, source) =>
            {
                for (var i = 0; i < span.Length; i++)
                {
                    var c = source[i];
                    span[i] = char.IsAsciiDigit(c) ? (char)('\u06F0' + (c - '0')) : c;
                }
            });

    public static string ToPersian(long value) => ToPersian(value.ToString(CultureInfo.InvariantCulture));
}
