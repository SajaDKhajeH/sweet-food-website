namespace Orak.Web.Public;

/// <summary>Where a buyer follows a parcel.</summary>
internal static class ParcelTracking
{
    /// <summary>Its page asks for the code; there is no documented address with the code in it.</summary>
    public const string PostSite = "https://tracking.post.ir/";

    private const int PostCodeLength = 24;

    /// <summary>The codes of other carriers are shorter.</summary>
    public static bool IsOfPost(string code) => code.Length == PostCodeLength && code.All(char.IsAsciiDigit);
}
