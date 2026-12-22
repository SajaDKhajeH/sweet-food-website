using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>
/// The one foreign host a page may load something from: the badge of e-Namad, which has to come from there (SHOP.md §7).
/// </summary>
internal static class TrustBadgeAddress
{
    public const string Origin = "https://trustseal.enamad.ir";

    private static readonly object Shown = new();

    public static string Page(TrustBadge badge) => $"{Origin}/?{Query(badge)}";

    public static string Image(TrustBadge badge) => $"{Origin}/logo.aspx?{Query(badge)}";

    /// <summary>Lets this response, and no other, load the image.</summary>
    public static void Allow(HttpContext context) => context.Items[Shown] = true;

    public static bool IsAllowed(HttpContext context) => context.Items.ContainsKey(Shown);

    private static string Query(TrustBadge badge) => $"id={Uri.EscapeDataString(badge.Id)}&Code={Uri.EscapeDataString(badge.Code)}";
}
