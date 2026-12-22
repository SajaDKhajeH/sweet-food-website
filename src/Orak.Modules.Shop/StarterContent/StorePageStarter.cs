using System.Text.Json;

namespace Orak.Modules.Shop.StarterContent;

/// <summary>A page a new shop begins with, as a draft. Its text is a resource, because code has no Persian text.</summary>
internal sealed record StorePageStarter(string Title, string Slug, string Body)
{
    private const string Resource = "Orak.Modules.Shop.StarterContent.store-pages.json";

    public static IReadOnlyList<StorePageStarter> ReadAll()
    {
        using var stream = typeof(StorePageStarter).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"{Resource} is not embedded.");
        return JsonSerializer.Deserialize<StorePageStarter[]>(stream, JsonSerializerOptions.Web)!;
    }
}
