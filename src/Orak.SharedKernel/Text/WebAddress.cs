namespace Orak.SharedKernel.Text;

/// <summary>Addresses that somebody types and visitors follow.</summary>
public static class WebAddress
{
    /// <returns>Whether it is a page elsewhere: nothing that runs a script, goes to another scheme or carries a password.</returns>
    public static bool IsHttps(string address) =>
        IsOnePiece(address)
        && address.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        && Uri.TryCreate(address, UriKind.Absolute, out var parsed)
        && parsed.Scheme == Uri.UriSchemeHttps
        && parsed.UserInfo.Length == 0;

    /// <returns>Whether it is a path of the site itself, such as <c>/products</c>.</returns>
    public static bool IsLocalPath(string address) =>
        IsOnePiece(address) && address.StartsWith('/') && !address.StartsWith("//", StringComparison.Ordinal);

    private static bool IsOnePiece(string address) =>
        !address.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\');
}
