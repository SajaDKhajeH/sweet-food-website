using System.Globalization;
using System.Text.RegularExpressions;

namespace Orak.Modules.Media.Storage;

/// <summary>Builds and checks paths inside a tenant's folder: <c>{yyyy}/{MM}/{assetId}/{variant}.{ext}</c>.</summary>
internal static partial class StoragePath
{
    public static string For(DateTimeOffset createdAt, Guid assetId, string variant, string extension)
    {
        var path = string.Create(
            CultureInfo.InvariantCulture, $"{createdAt.UtcDateTime:yyyy'/'MM}/{assetId:N}/{variant}.{extension}");
        return IsValid(path) ? path : throw new ArgumentException("Not a storage name.", nameof(variant));
    }

    /// <summary>
    /// Only what <see cref="For"/> can build. There is no dot except before the extension, so nothing can
    /// climb out of the folder, name a drive or reach an alternate stream.
    /// </summary>
    public static bool IsValid(string? path) => path is not null && Shape().IsMatch(path);

    [GeneratedRegex(@"\A[0-9]{4}/[0-9]{2}/[0-9a-f]{32}/[a-z0-9]+(-[a-z0-9]+)*\.[a-z0-9]{1,5}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();
}
