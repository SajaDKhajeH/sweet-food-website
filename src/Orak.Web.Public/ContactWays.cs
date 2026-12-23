using Orak.Modules.Content.Services;

namespace Orak.Web.Public;

/// <summary>How to reach the shop at once.</summary>
/// <param name="Phone">The mobile number where there is one; as digits for a link.</param>
/// <param name="Messengers">Of the social links those that open a chat.</param>
public sealed record ContactWays(string? Phone, IReadOnlyList<SocialLink> Messengers)
{
    private static readonly SocialNetwork[] MessengerNetworks =
        [SocialNetwork.WhatsApp, SocialNetwork.Telegram, SocialNetwork.Eitaa, SocialNetwork.Rubika];

    public static readonly ContactWays None = new(null, []);

    public bool Any => Phone is not null || Messengers.Count > 0;

    public static ContactWays Of(SiteProfile site) => new(
        site.Mobile ?? site.Phone,
        [.. (site.SocialLinks ?? []).Where(l => MessengerNetworks.Contains(l.Network))]);
}
