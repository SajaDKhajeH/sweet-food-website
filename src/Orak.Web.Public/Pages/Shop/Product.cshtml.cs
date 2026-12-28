using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;

namespace Orak.Web.Public.Pages.Shop;

[OutputCache(PolicyName = PageCachePolicy.Product)]
public sealed class ProductModel(
    ShopCatalogReader catalog,
    ShopCartReader carts,
    StorePageReader pages,
    LengthGuideReader guides,
    ReviewReader reviews,
    LoginCodeDelivery logins,
    CurrentSite sites) : PageModel
{
    public ShopProductDetails Product { get; private set; } = null!;

    /// <summary>The chosen colour; without a choice the first that is available. Null if there is none at all.</summary>
    public ShopProductColor? Color { get; private set; }

    /// <summary>One variant for each colour, whatever sizes it comes in.</summary>
    public IReadOnlyList<ShopProductColor> Colors { get; private set; } = [];

    /// <summary>The variants of the chosen colour that a size has to be chosen of; none for what has no sizes.</summary>
    public IReadOnlyList<ShopProductColor> Sizes { get; private set; } = [];

    /// <summary>Of <see cref="Sizes"/>. Null until the buyer has chosen one: nobody should get a size by oversight.</summary>
    public ShopProductColor? ChosenSize { get; private set; }

    /// <summary>What of the chosen colour can be bought: of the chosen size, or else of the one there is the most of.</summary>
    public decimal Available => ChosenSize?.Available ?? Sizes.Select(s => s.Available).Append(Color?.Available ?? 0).Max();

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

    /// <summary>Of the published ones; none as well where the shop does not show them.</summary>
    public ReviewSummary Reviews { get; private set; } = ReviewSummary.None;

    public IReadOnlyList<ShownReview> LatestReviews { get; private set; } = [];

    /// <summary>A buyer can sign in and gets to the form from here.</summary>
    public bool CanReview { get; private set; }

    public async Task<IActionResult> OnGetAsync(string slug, string? color, string? variant, string? quantity, CancellationToken ct)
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

        // The one with the size says the colour too, unless another one was chosen.
        var sized = Guid.TryParse(variant, out var sizedId)
            ? product.Variants.FirstOrDefault(v => v.Id == sizedId && v.SizeName is not null)
            : null;
        Color = chosen ?? sized ?? product.Variants.FirstOrDefault(v => v.IsAvailable) ?? product.Variants.FirstOrDefault();
        if (product.Variants.Any(v => v.SizeName is not null))
        {
            Colors = [.. product.Variants.GroupBy(v => v.Name).Select(c => c.FirstOrDefault(v => v.IsAvailable) ?? c.First())];
            Color = Colors.FirstOrDefault(c => c.Name == Color?.Name);
            Sizes = [.. product.Variants.Where(v => v.Name == Color?.Name && v.SizeName is not null)];
            ChosenSize = Sizes.FirstOrDefault(s => s.SizeName == sized?.SizeName && s.IsAvailable)
                ?? (Sizes is [{ IsAvailable: true } only] ? only : null);
        }
        else
        {
            Colors = product.Variants;
        }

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

        Reviews = product.Rating is null ? ReviewSummary.None : await reviews.SummarizeAsync(product.Slug, ct);
        LatestReviews = Reviews.Count > 0 ? await reviews.ListAsync(product.Slug, null, 1, ReviewReader.LatestCount, ct) : [];
        CanReview = await logins.WorksAsync(ct) && (Reviews.Count > 0 || await reviews.AreOfferedAsync(ct));
        return Page();
    }
}
