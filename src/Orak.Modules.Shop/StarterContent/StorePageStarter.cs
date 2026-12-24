namespace Orak.Modules.Shop.StarterContent;

/// <summary>A page a new shop begins with, as a draft.</summary>
internal sealed record StorePageStarter(string Title, string Slug, string Body)
{
    /// <summary>Instead of <see cref="Body"/> in a shop that sells no fabric; null where the two are the same.</summary>
    public string? BodyWithoutFabric { get; init; }

    /// <summary>In a shop for clothing; null where nothing about it is special.</summary>
    public string? BodyForClothing { get; init; }

    public static IReadOnlyList<StorePageStarter> ReadAll(bool hasFabric, bool hasClothing) =>
    [
        .. StarterResource.Read<StorePageStarter[]>("store-pages.json")
            .Select(p => p with { Body = (hasClothing ? p.BodyForClothing : null) ?? (hasFabric ? null : p.BodyWithoutFabric) ?? p.Body }),
    ];
}
