namespace Orak.Modules.Shop.StarterContent;

/// <summary>A page a new shop begins with, as a draft.</summary>
internal sealed record StorePageStarter(string Title, string Slug, string Body)
{
    public static IReadOnlyList<StorePageStarter> ReadAll() => StarterResource.Read<StorePageStarter[]>("store-pages.json");
}
