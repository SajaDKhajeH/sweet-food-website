using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.Web.Common;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>
/// The products a visitor has kept, with or without signing in (F-SHP-80 to F-SHP-82). Whoever asks for JSON gets it: the
/// script that fills the hearts of all other pages.
/// </summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FavoritesModel(
    CurrentFavorites favorites,
    ShopCatalogReader catalog,
    ShopCartReader carts,
    LoginCodeDelivery loginCodes,
    CurrentBuyer currentBuyer,
    IStringLocalizer<SharedResource> localizer) : PageModel
{
    public IReadOnlyList<ShopProductCard> Products { get; private set; } = [];

    /// <summary>Those that the shop does not show at the moment.</summary>
    public int HiddenCount { get; private set; }

    /// <summary>Null for a guest.</summary>
    public SignedInBuyer? Buyer { get; private set; }

    /// <summary>Whether this shop has accounts at all.</summary>
    public bool CanSignIn { get; private set; }

    /// <summary>A product has just been added.</summary>
    public bool IsAdded { get; private set; }

    public Error? Problem { get; private set; }

    public Task<IActionResult> OnGetAsync(bool added, CancellationToken ct)
    {
        IsAdded = added;
        return ShowAsync(ct);
    }

    public async Task<IActionResult> OnGetStateAsync(CancellationToken ct) =>
        new JsonResult(new { products = (await favorites.ListShownAsync(ct)).Select(id => id.ToString("N")) });

    public async Task<IActionResult> OnPostAddAsync(Guid product, CancellationToken ct)
    {
        var added = await favorites.AddAsync(product, ct);
        if (IsForScript)
        {
            return added.IsSuccess
                ? await CountAsync(ct)
                : new JsonResult(new { problem = localizer[added.Error!.MessageKey].Value }) { StatusCode = StatusCodes.Status409Conflict };
        }

        if (added.IsSuccess)
        {
            return Redirect(FavoriteAddress.Added);
        }

        Problem = added.Error;
        return await ShowAsync(ct);
    }

    public async Task<IActionResult> OnPostRemoveAsync(Guid product, CancellationToken ct)
    {
        await favorites.RemoveAsync(product, ct);
        return IsForScript ? await CountAsync(ct) : Redirect(FavoriteAddress.List);
    }

    private bool IsForScript => Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);

    private async Task<IActionResult> CountAsync(CancellationToken ct) => new JsonResult(new { count = (await favorites.ListShownAsync(ct)).Count });

    private async Task<IActionResult> ShowAsync(CancellationToken ct)
    {
        var all = await favorites.ListAsync(ct);
        Products = await catalog.ListProductsAsync(all, ct);
        HiddenCount = all.Count - Products.Count;
        await favorites.TellCountAsync(Products.Count, ct);
        Buyer = await currentBuyer.GetAsync(ct);
        CanSignIn = Buyer is null && await carts.IsOrderingEnabledAsync(ct) && await loginCodes.WorksAsync(ct);
        return Page();
    }
}
