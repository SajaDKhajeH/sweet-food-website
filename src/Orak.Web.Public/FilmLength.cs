using System.Globalization;
using Orak.SharedKernel.Text;

namespace Orak.Web.Public;

internal static class FilmLength
{
    /// <returns>Such as "3:07", in Persian digits.</returns>
    public static string Text(int seconds)
    {
        var length = TimeSpan.FromSeconds(seconds);
        return FaDigits.ToPersian(length.ToString(length.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture));
    }
}
