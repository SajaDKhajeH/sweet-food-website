using Microsoft.Extensions.Localization;
using Orak.Modules.Content.Services;

namespace Orak.Web.Common;

internal static class SocialNetworkNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, SocialNetwork network) => network switch
    {
        SocialNetwork.Instagram => localizer["Social.Network.Instagram"],
        SocialNetwork.Telegram => localizer["Social.Network.Telegram"],
        SocialNetwork.WhatsApp => localizer["Social.Network.WhatsApp"],
        SocialNetwork.Eitaa => localizer["Social.Network.Eitaa"],
        SocialNetwork.Rubika => localizer["Social.Network.Rubika"],
        SocialNetwork.Aparat => localizer["Social.Network.Aparat"],
        _ => throw new ArgumentOutOfRangeException(nameof(network), network, "A network without a name."),
    };
}
