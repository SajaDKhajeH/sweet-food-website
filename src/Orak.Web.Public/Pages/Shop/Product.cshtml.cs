using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

public sealed class ProductModel(ShopCatalogReader catalog, ISiteProfileReader sites) : PageModel
{
    private static readonly SocialNetwork[] MessengerNetworks =
        [SocialNetwork.WhatsApp, SocialNetwork.Telegram, SocialNetwork.Eitaa, SocialNetwork.Rubika];

    public ShopProductDetails Product { get; private set; } = null!;

    /// <summary>The chosen colour; without a choice the first that is available. Null if there is none at all.</summary>
    public ShopProductColor? Color { get; private set; }

    /// <summary>The picture of the chosen colour first.</summary>
    public IReadOnlyList<MediaImage> Gallery { get; private set; } = [];

    // Online ordering does not exist yet, so every shop is a catalogue: the buyer calls or writes (SHOP.md §3).
    public string? Phone { get; private set; }

    public IReadOnlyList<SocialLink> Messengers { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(string slug, string? color, CancellationToken ct)
    {
        if (await catalog.FindProductAsync(slug, ct) is not { } product)
        {
            return NotFound();
        }

        Product = product;
        var chosen = Guid.TryParse(color, out var id) ? product.Variants.FirstOrDefault(v => v.Id == id) : null;
        Color = chosen ?? product.Variants.FirstOrDefault(v => v.IsAvailable) ?? product.Variants.FirstOrDefault();

        // Without a choice the cover stays first; the other colours' own pictures follow the gallery.
        var pictures = new[] { chosen?.Image }.Concat(product.Images).Concat(product.Variants.Select(v => v.Image));
        Gallery = [.. pictures.OfType<MediaImage>().DistinctBy(i => i.Id)];

        var site = await sites.GetAsync(ct);
        Phone = site.Mobile ?? site.Phone;
        Messengers = [.. (site.SocialLinks ?? []).Where(l => MessengerNetworks.Contains(l.Network))];
        return Page();
    }
}
