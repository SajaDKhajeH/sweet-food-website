using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Orak.Modules.Content.Services;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Content.Domain;

/// <summary>
/// Turns what an owner types, a handle or an address, into one canonical URL. The host always comes from the list
/// here, so a stored link can lead nowhere but to its network.
/// </summary>
internal static partial class SocialLinks
{
    // The first host of each network is the one stored.
    private static readonly FrozenDictionary<SocialNetwork, string[]> Hosts = new Dictionary<SocialNetwork, string[]>
    {
        [SocialNetwork.Instagram] = ["instagram.com"],
        [SocialNetwork.Telegram] = ["t.me", "telegram.me"],
        [SocialNetwork.WhatsApp] = ["wa.me"],
        [SocialNetwork.Eitaa] = ["eitaa.com"],
        [SocialNetwork.Rubika] = ["rubika.ir"],
        [SocialNetwork.Aparat] = ["aparat.com"],
    }.ToFrozenDictionary();

    public static string? Normalize(SocialNetwork network, string input)
    {
        var text = PersianText.Normalize(input);
        if (network == SocialNetwork.WhatsApp && MobileNumber.TryNormalize(text, out var mobile))
        {
            return $"https://wa.me/98{mobile[1..]}";
        }

        var path = text.Contains('/') ? PathOnNetwork(network, text) : text.TrimStart('@');
        var valid = path is not null
            && (network == SocialNetwork.WhatsApp ? PhonePath() : AccountPath()).IsMatch(path);

        return valid ? $"https://{Hosts[network][0]}/{path}" : null;
    }

    private static string? PathOnNetwork(SocialNetwork network, string text)
    {
        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "https://" + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return null;
        }

        var host = uri.Host.StartsWith("www.", StringComparison.Ordinal) ? uri.Host[4..] : uri.Host;
        return Hosts[network].Contains(host) ? uri.AbsolutePath.Trim('/') : null;
    }

    // Eitaa, Telegram and Rubika have two-part addresses for invitations.
    [GeneratedRegex(@"^((joinchat|joing|joinc)/)?[A-Za-z0-9_.+-]{1,100}\z")]
    private static partial Regex AccountPath();

    [GeneratedRegex(@"^[1-9][0-9]{7,14}\z")]
    private static partial Regex PhonePath();
}
