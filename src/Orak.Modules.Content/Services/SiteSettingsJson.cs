using System.Text.Json;

namespace Orak.Modules.Content.Services;

internal static class SiteSettingsJson
{
    public const string PrimaryColorToken = "color-primary";

    /// <summary>The key of the icon of a network, beside the one of its link.</summary>
    public static string IconKey(SocialNetwork network) => $"{network}Icon";

    public static string Write(IDictionary<string, string> values) => JsonSerializer.Serialize(values);

    public static IReadOnlyList<SocialLink> SocialLinks(string json)
    {
        var links = Read(json);
        return
        [
            .. Enum.GetValues<SocialNetwork>()
                .Where(network => links.ContainsKey(network.ToString()))
                .Select(network => new SocialLink(network, links[network.ToString()], Icon(network))),
        ];

        Guid? Icon(SocialNetwork network) =>
            Guid.TryParse(links.GetValueOrDefault(IconKey(network)), out var id) ? id : null;
    }

    public static string? PrimaryColor(string json) => Read(json).GetValueOrDefault(PrimaryColorToken);

    private static Dictionary<string, string> Read(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
}
