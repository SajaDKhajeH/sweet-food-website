using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Changes the prices of many products in two steps: first the user sees every old and new price, then exactly these
/// are stored, all of them or none (F-SHP-33). For the tenant owner only (SECURITY.md §3).
/// </summary>
public sealed class PriceChangeService(
    OrakDbContext db, IPermissionGuard guard, IAuditService audit, ICacheInvalidationPublisher cache)
{
    private const decimal MaxPercent = 1_000;
    private const int Rial = ShopProductValidator.RialPerToman;

    /// <returns>The products whose price would change, also drafts, by category and name. Nothing is stored.</returns>
    public async Task<Result<IReadOnlyList<PriceChangeItem>>> PreviewAsync(PriceChangeInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.ChangeManyPrices) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<PriceChangeItem>>(denied.Error!);
        }

        if (!PersianNumber.TryParse(input.Value, out var value)
            || value <= 0
            || (input.IsPercent ? value > MaxPercent : value > ShopProductValidator.MaxPriceToman || !decimal.IsInteger(value))
            || !PriceChangeInput.RoundingChoices.Contains(input.RoundToToman))
        {
            return Result.Failure<IReadOnlyList<PriceChangeItem>>(ShopErrors.PriceChangeInvalid.For(nameof(input.Value)));
        }

        var stored = await (
            from p in db.Set<ShopProduct>().AsNoTracking()
            join c in db.Set<ShopCategory>() on p.CategoryId equals c.Id
            where p.Status != PublishStatus.Archived && (input.CategoryId == null || p.CategoryId == input.CategoryId)
            orderby c.SortOrder, c.Name, p.Name, p.Id
            select new { p.Id, p.Name, Category = c.Name, p.SaleUnit, Toman = p.UnitPriceRial / Rial }).ToListAsync(ct);
        IReadOnlyList<PriceChangeItem> items =
        [
            .. stored
                .Select(p => new PriceChangeItem(p.Id, p.Name, p.Category, p.SaleUnit, p.Toman, NewPrice(p.Toman, value, input)))
                .Where(i => i.NewToman != i.OldToman),
        ];
        return items.Any(i => !IsPrice(i.NewToman))
            ? Result.Failure<IReadOnlyList<PriceChangeItem>>(ShopErrors.PriceChangeOutOfRange.For(nameof(input.Value)))
            : Result.Success(items);
    }

    /// <summary>Stores what the user saw and left ticked.</summary>
    /// <param name="items">Of <see cref="PreviewAsync"/>.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> ApplyAsync(IReadOnlyCollection<PriceChangeItem> items, CancellationToken ct)
    {
        if (guard.Require(Permission.ChangeManyPrices) is { IsSuccess: false } denied)
        {
            return denied;
        }

        if (items.Any(i => !IsPrice(i.NewToman)))
        {
            return Result.Failure(ShopErrors.PriceChangeOutOfRange);
        }

        db.ChangeTracker.Clear();
        var wanted = items.ToDictionary(i => i.Id);
        var ids = wanted.Keys.ToList();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Before the products, as an order does it: its lines refer to the product after it took the stock.
        var variants = await db.Set<ShopProductVariant>().Where(v => ids.Contains(v.ProductId)).Select(v => v.Id).ToListAsync(ct);
        await StockReservation.LockAsync(db, variants, ct);
        var products = await db.Set<ShopProduct>().Where(p => ids.Contains(p.Id)).ToListAsync(ct);
        if (products.Count != wanted.Count || products.Any(p => p.UnitPriceRial != wanted[p.Id].OldToman * Rial))
        {
            return Result.Failure(ShopErrors.PriceChangeConflict);
        }

        foreach (var product in products)
        {
            var before = product.UnitPriceRial;
            product.ChangePrice(wanted[product.Id].NewToman * Rial);
            audit.Record(ShopProductService.PriceChanged(product, before));
        }

        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(ShopErrors.PriceChangeConflict);
        }

        return Result.Success();
    }

    private static decimal NewPrice(decimal toman, decimal value, PriceChangeInput input)
    {
        var change = input.IsPercent ? toman * value / 100 : value;
        var exact = input.IsDecrease ? toman - change : toman + change;
        return Math.Round(exact / input.RoundToToman, MidpointRounding.AwayFromZero) * input.RoundToToman;
    }

    private static bool IsPrice(decimal toman) =>
        toman is > 0 and <= ShopProductValidator.MaxPriceToman && decimal.IsInteger(toman);
}
