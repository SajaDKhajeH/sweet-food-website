using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;

namespace Orak.Web.Public.Pages.Shop;

[OutputCache(PolicyName = PageCachePolicy.Product)]
public sealed class ProductModel(ShopCatalogReader catalog, ShopCartReader carts, StorePageReader pages, LengthGuideReader guides, CurrentSite sites) : PageModel
{
    public ShopProductDetails Product { get; private set; } = null!;

    /// <summary>The chosen colour; without a choice the first that is available. Null if there is none at all.</summary>
    public ShopProductColor? Color { get; private set; }

    /// <summary>The picture of the chosen colour first.</summary>
    public IReadOnlyList<MediaImage> Gallery { get; private set; } = [];

    /// <summary>Otherwise the shop is a catalogue, and the buyer calls or writes to order (SHOP.md §3).</summary>
    public bool IsOrderingEnabled { get; private set; }

    /// <summary>As the buyer typed it, or the smallest.</summary>
    public string Quantity { get; private set; } = string.Empty;

    /// <summary>For "how much do I need?"; null where a buyer cannot choose a length or the shop does not show it.</summary>
    public LengthGuideNumbers? LengthGuide { get; private set; }

    public ContactWays Contact { get; private set; } = ContactWays.None;

    /// <summary>The ways to send an order; none in a catalogue.</summary>
    public IReadOnlyList<string> Shipping { get; private set; } = [];

    /// <summary>The page about sending something back; null while it is not published.</summary>
    public StorePageLink? Returns { get; private set; }

    public async Task<IActionResult> OnGetAsync(string slug, string? color, string? quantity, CancellationToken ct)
    {
        if (await catalog.FindProductAsync(slug, ct) is not { } product)
        {
            return NotFound();
        }

        Product = product;
        var chosen = Guid.TryParse(color, out var id) ? product.Variants.FirstOrDefault(v => v.Id == id) : null;
        if (color is not null && chosen is null)
        {
            // Anybody can make up as many of these addresses as they like.
            PageCachePolicy.DoNotKeep(HttpContext);
        }

        Color = chosen ?? product.Variants.FirstOrDefault(v => v.IsAvailable) ?? product.Variants.FirstOrDefault();

        // Without a choice the cover stays first; the other colours' own pictures follow the gallery.
        var pictures = new[] { chosen?.Image }.Concat(product.Images).Concat(product.Variants.Select(v => v.Image));
        Gallery = [.. pictures.OfType<MediaImage>().DistinctBy(i => i.Id)];

        IsOrderingEnabled = await carts.IsOrderingEnabledAsync(ct);

        // Sent back by the cart, which refused it, or typed before another colour was chosen.
        Quantity = quantity ?? PersianNumber.Format(product.MinQuantity);

        LengthGuide = IsOrderingEnabled && product.SaleUnit == SaleUnit.Metre && Color is { IsAvailable: true }
            ? await guides.FindAsync(ct)
            : null;

        Contact = ContactWays.Of(await sites.GetAsync(ct));
        Shipping = await carts.ListShippingNamesAsync(ct);
        Returns = IsOrderingEnabled ? await pages.FindReturnsAsync(ct) : null;
        return Page();
    }
}
