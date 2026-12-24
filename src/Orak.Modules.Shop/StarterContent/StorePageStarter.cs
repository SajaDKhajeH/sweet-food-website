namespace Orak.Modules.Shop.StarterContent;

/// <summary>A page a new shop begins with, as a draft.</summary>
internal sealed record StorePageStarter(string Title, string Slug, string Body)
{
    /// <summary>Instead of <see cref="Body"/> in a shop that sells no fabric; null where the two are the same.</summary>
    public string? BodyWithoutFabric { get; init; }

    public static IReadOnlyList<StorePageStarter> ReadAll(bool hasFabric) =>
    [
        .. StarterResource.Read<StorePageStarter[]>("store-pages.json")
            .Select(p => hasFabric || p.BodyWithoutFabric is not { } body ? p : p with { Body = body }),
    ];
}
