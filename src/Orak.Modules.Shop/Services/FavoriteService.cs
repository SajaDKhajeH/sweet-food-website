using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// The products a visitor has kept (FAVORITES-PRODUCT-PLAN.md). Every query about a buyer names the buyer; what a guest
/// has kept comes from the browser and is only checked here.
/// </summary>
public sealed class FavoriteService(OrakDbContext db, TimeProvider clock)
{
    private IQueryable<ShopProduct> Published => ShopCatalogReader.Published(db);

    /// <returns>Also what visitors cannot see at the moment; the one added last comes first.</returns>
    public async Task<IReadOnlyList<Guid>> ListAsync(SignedInBuyer buyer, CancellationToken ct) =>
        await InOrder(Of(buyer)).ToListAsync(ct);

    /// <returns>Only what visitors can see; the one added last comes first.</returns>
    public async Task<IReadOnlyList<Guid>> ListShownAsync(SignedInBuyer buyer, CancellationToken ct) =>
        await InOrder(Of(buyer).Where(f => Published.Any(p => p.Id == f.ProductId))).ToListAsync(ct);

    /// <returns>Those of the products that visitors can see, in the same order.</returns>
    public async Task<IReadOnlyList<Guid>> OnlyShownAsync(IReadOnlyList<Guid> products, CancellationToken ct)
    {
        if (products.Count == 0)
        {
            return [];
        }

        var shown = await Published.Where(p => products.Contains(p.Id)).Select(p => p.Id).ToHashSetAsync(ct);
        return [.. products.Where(shown.Contains)];
    }

    /// <summary>Adds a product to what a guest has kept.</summary>
    public async Task<Result> AddAsync(FavoriteList guest, Guid product, CancellationToken ct)
    {
        if (!await Published.AnyAsync(p => p.Id == product, ct))
        {
            return Result.Failure(ShopErrors.FavoriteNotFound);
        }

        if (!guest.TryAdd(product))
        {
            guest.KeepOnly(await OnlyShownAsync(guest.Products, ct));
            if (!guest.TryAdd(product))
            {
                return Result.Failure(ShopErrors.TooManyFavorites);
            }
        }

        return Result.Success();
    }

    /// <summary>One that is there already stays where it is.</summary>
    public async Task<Result> AddAsync(SignedInBuyer buyer, Guid product, CancellationToken ct)
    {
        if (!await Published.AnyAsync(p => p.Id == product, ct))
        {
            return Result.Failure(ShopErrors.FavoriteNotFound);
        }

        if (await Of(buyer).AnyAsync(f => f.ProductId == product, ct))
        {
            return Result.Success();
        }

        if (await MakeRoomAsync(buyer, 1, ct) == 0)
        {
            return Result.Failure(ShopErrors.TooManyFavorites);
        }

        await SaveAsync(buyer, [product], ct);
        return Result.Success();
    }

    /// <summary>Moves what a guest has kept into the account the guest has signed in to, as far as there is room.</summary>
    public async Task TakeOverAsync(SignedInBuyer buyer, FavoriteList guest, CancellationToken ct)
    {
        // Hidden ones too: they may come back. What this shop has never had is forgotten.
        var wanted = guest.Products;
        var known = await db.Set<ShopProduct>().Where(p => wanted.Contains(p.Id)).Select(p => p.Id).ToHashSetAsync(ct);
        known.ExceptWith(await ListAsync(buyer, ct));
        if (known.Count > 0)
        {
            var room = await MakeRoomAsync(buyer, known.Count, ct);
            await SaveAsync(buyer, [.. wanted.Where(known.Contains).Take(room)], ct);
        }
    }

    public Task RemoveAsync(SignedInBuyer buyer, Guid product, CancellationToken ct) =>
        Of(buyer).Where(f => f.ProductId == product).ExecuteDeleteAsync(ct);

    /// <summary>Forgets what visitors cannot see, but only when there is not enough room without that.</summary>
    /// <returns>How many can be added. Two requests at once may pass the limit by what they add.</returns>
    private async Task<int> MakeRoomAsync(SignedInBuyer buyer, int wanted, CancellationToken ct)
    {
        async Task<int> Room() => Math.Max(0, FavoriteList.MaxCount - await Of(buyer).CountAsync(ct));
        if (await Room() is var room && room >= wanted)
        {
            return room;
        }

        await Of(buyer).Where(f => !Published.Any(p => p.Id == f.ProductId)).ExecuteDeleteAsync(ct);
        return await Room();
    }

    /// <param name="buyer">Whose list.</param>
    /// <param name="products">The first one will be the first of the list.</param>
    /// <param name="ct">Cancels the operation.</param>
    private async Task SaveAsync(SignedInBuyer buyer, IReadOnlyList<Guid> products, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        db.AddRange(products.Select((product, index) => new BuyerFavorite(buyer.Id, product, now.AddMilliseconds(-index))));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // The same press, sent twice at once, or two pages that opened after the sign-in.
            db.ChangeTracker.Clear();
            if (products.Except(await ListAsync(buyer, ct)).Any())
            {
                throw;
            }
        }
    }

    private IQueryable<BuyerFavorite> Of(SignedInBuyer buyer) => db.Set<BuyerFavorite>().Where(f => f.BuyerId == buyer.Id);

    /// <remarks>Many requests at once can pass the limit; nobody can make a page of thousands of products with them.</remarks>
    private static IQueryable<Guid> InOrder(IQueryable<BuyerFavorite> favorites) =>
        favorites.OrderByDescending(f => f.AddedAt).ThenBy(f => f.ProductId).Select(f => f.ProductId).Take(FavoriteList.MaxCount);
}
