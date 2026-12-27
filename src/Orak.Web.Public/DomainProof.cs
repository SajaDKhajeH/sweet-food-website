using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>
/// Shows e-Namad that the shop owns its domain, in both ways it asks for: a meta tag on the home page, and an address
/// with the name of the code (SHOP.md §7).
/// </summary>
internal static class DomainProof
{
    /// <summary>The name of the meta tag.</summary>
    public const string MetaName = "enamad";

    private static readonly string[] Reads = [HttpMethods.Get, HttpMethods.Head];

    public static void MapDomainProof(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapMethods("/{code}.txt", Reads, async (string code, DomainProofReader proofs, CancellationToken ct) =>
            await proofs.FindAsync(ct) is { } proof && proof == code ? Results.Text(proof) : Results.NotFound());
}
