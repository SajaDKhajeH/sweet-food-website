using Orak.Modules.Content.Services;

namespace Orak.Web.Public;

/// <summary>One circle of the contact button: a number to call, an account in a network, or the email address.</summary>
/// <param name="Phone">As digits, where this is a number.</param>
/// <param name="Network">Where this is an account.</param>
public sealed record ContactChoice(string Address, string? Phone = null, SocialNetwork? Network = null)
{
    // Those that open a chat first. Nobody is reached through Aparat, which only shows videos.
    private static readonly SocialNetwork[] Networks =
        [SocialNetwork.WhatsApp, SocialNetwork.Telegram, SocialNetwork.Eitaa, SocialNetwork.Rubika, SocialNetwork.Instagram];

    /// <summary>Everything a visitor can reach the business by, the nearest to the button first.</summary>
    public static IReadOnlyList<ContactChoice> Of(SiteProfile site)
    {
        var links = site.SocialLinks ?? [];
        return
        [
            .. new[] { site.Mobile, site.Phone }.OfType<string>().Distinct().Select(n => new ContactChoice($"tel:{n}", Phone: n)),
            .. Networks.SelectMany(n => links.Where(l => l.Network == n)).Select(l => new ContactChoice(l.Url, Network: l.Network)),
            .. new[] { site.Email }.OfType<string>().Select(e => new ContactChoice($"mailto:{e}")),
        ];
    }
}
