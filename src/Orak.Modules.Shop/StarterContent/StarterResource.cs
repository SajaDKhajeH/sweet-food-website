using System.Text.Json;

namespace Orak.Modules.Shop.StarterContent;

/// <summary>The texts of the starter content are embedded files, because code has no Persian text.</summary>
internal static class StarterResource
{
    public static T Read<T>(string file)
    {
        var resource = $"Orak.Modules.Shop.StarterContent.{file}";
        using var stream = typeof(StarterResource).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"{resource} is not embedded.");
        return JsonSerializer.Deserialize<T>(stream, JsonSerializerOptions.Web)!;
    }
}
