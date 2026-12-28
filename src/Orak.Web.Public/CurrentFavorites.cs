using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Public;

/// <summary>
/// The favourites of this visitor: of the account when somebody is signed in, otherwise of the browser. Works only below
/// <see cref="FavoriteAddress.List"/>, because the browser sends its list nowhere else.
/// </summary>
public sealed class CurrentFavorites(FavoriteService favorites, CurrentBuyer currentBuyer, IHttpContextAccessor accessor)
{
    private FavoriteList? _guest;

    private HttpContext Context => accessor.HttpContext!;

    private FavoriteList Guest => _guest ??= FavoriteCookies.ReadGuest(Context.Request);

    /// <returns>Also what visitors cannot see at the moment; the one added last comes first.</returns>
    public async Task<IReadOnlyList<Guid>> ListAsync(CancellationToken ct) =>
        await FindBuyerAsync(ct) is { } buyer ? await favorites.ListAsync(buyer, ct) : Guest.Products;

    /// <summary>Tells the browser too how many they are.</summary>
    /// <returns>Those that visitors can see.</returns>
    public async Task<IReadOnlyList<Guid>> ListShownAsync(CancellationToken ct)
    {
        var shown = await FindBuyerAsync(ct) is { } buyer
            ? await favorites.ListShownAsync(buyer, ct)
            : await favorites.OnlyShownAsync(Guest.Products, ct);
        await TellCountAsync(shown.Count, ct);
        return shown;
    }

    /// <param name="count">How many of them visitors can see.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task TellCountAsync(int count, CancellationToken ct) =>
        FavoriteCookies.WriteCount(Context.Response, count, await currentBuyer.GetAsync(ct) is not null);

    public async Task<Result> AddAsync(Guid product, CancellationToken ct)
    {
        if (await FindBuyerAsync(ct) is { } buyer)
        {
            return await favorites.AddAsync(buyer, product, ct);
        }

        var added = await favorites.AddAsync(Guest, product, ct);
        if (added.IsSuccess)
        {
            FavoriteCookies.WriteGuest(Context.Response, Guest);
        }

        return added;
    }

    /// <summary>One that is not there is no error.</summary>
    public async Task RemoveAsync(Guid product, CancellationToken ct)
    {
        if (await FindBuyerAsync(ct) is { } buyer)
        {
            await favorites.RemoveAsync(buyer, product, ct);
            return;
        }

        Guest.Remove(product);
        FavoriteCookies.WriteGuest(Context.Response, Guest);
    }

    /// <summary>Whoever has signed in since takes along what the browser has kept.</summary>
    private async Task<SignedInBuyer?> FindBuyerAsync(CancellationToken ct)
    {
        var buyer = await currentBuyer.GetAsync(ct);
        if (buyer is not null && Guest.Products.Count > 0)
        {
            await favorites.TakeOverAsync(buyer, Guest, ct);
            _guest = FavoriteList.Parse(null);
            FavoriteCookies.WriteGuest(Context.Response, _guest);
        }

        return buyer;
    }
}
