using System.Text.Json;

namespace Orak.Modules.Content.Services;

internal static class SiteSettingsJson
{
    public const string PrimaryColorToken = "color-primary";

    public static string Write(IDictionary<string, string> values) => JsonSerializer.Serialize(values);

    public static IReadOnlyList<SocialLink> SocialLinks(string json)
    {
        var links = Read(json);
        return
        [
            .. Enum.GetValues<SocialNetwork>()
                .Where(network => links.ContainsKey(network.ToString()))
                .Select(network => new SocialLink(network, links[network.ToString()])),
        ];
    }

    public static string? PrimaryColor(string json) => Read(json).GetValueOrDefault(PrimaryColorToken);

    private static Dictionary<string, string> Read(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
}
