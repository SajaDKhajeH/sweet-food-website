using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;

namespace Orak.Web.Public.Pages.Shop;

[OutputCache(PolicyName = PageCachePolicy.Product)]
public sealed class ProductModel(ShopCatalogReader catalog, ShopCartReader carts, CurrentSite sites) : PageModel
{
    private static readonly SocialNetwork[] MessengerNetworks =
        [SocialNetwork.WhatsApp, SocialNetwork.Telegram, SocialNetwork.Eitaa, SocialNetwork.Rubika];

    public ShopProductDetails Product { get; private set; } = null!;

    /// <summary>The chosen colour; without a choice the first that is available. Null if there is none at all.</summary>
    public ShopProductColor? Color { get; private set; }

    /// <summary>The picture of the chosen colour first.</summary>
    public IReadOnlyList<MediaImage> Gallery { get; private set; } = [];

    /// <summary>Otherwise the shop is a catalogue, and the buyer calls or writes (SHOP.md §3).</summary>
    public bool IsOrderingEnabled { get; private set; }

    /// <summary>As the buyer typed it, or the smallest.</summary>
    public string Quantity { get; private set; } = string.Empty;

    /// <summary>With the typed quantity.</summary>
    public SaleQuantityProblem Problem { get; private set; }

    public string? Phone { get; private set; }

    public IReadOnlyList<SocialLink> Messengers { get; private set; } = [];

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
        if (IsOrderingEnabled)
        {
            // Sent back by the cart, which refused it.
            Quantity = quantity ?? PersianNumber.Format(product.MinQuantity);
            Problem = quantity is null || Color is null ? SaleQuantityProblem.None
                : !SaleQuantity.TryParse(quantity, out var wanted) ? SaleQuantityProblem.OffStep
                : SaleQuantity.Check(wanted, product.MinQuantity, product.QuantityStep, Color.Available);
            return Page();
        }

        var site = await sites.GetAsync(ct);
        Phone = site.Mobile ?? site.Phone;
        Messengers = [.. (site.SocialLinks ?? []).Where(l => MessengerNetworks.Contains(l.Network))];
        return Page();
    }
}
