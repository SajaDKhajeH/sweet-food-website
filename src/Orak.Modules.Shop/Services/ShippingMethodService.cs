using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>The ways to send an order. For the owner only, because they cost the buyer money (SECURITY.md §3).</summary>
public sealed class ShippingMethodService(
    OrakDbContext db, IPermissionGuard guard, IAuditService audit, ICacheInvalidationPublisher cache)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    /// <returns>Every method, active or not, in the order of the checkout.</returns>
    public async Task<Result<IReadOnlyList<ShippingMethodItem>>> ListAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditShopSettings) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<ShippingMethodItem>>(denied.Error!);
        }

        return Result.Success<IReadOnlyList<ShippingMethodItem>>(await Ordered(db.Set<ShippingMethod>().AsNoTracking())
            .Select(m => new ShippingMethodItem(
                m.Id,
                m.Name,
                m.PriceRial / ShopProductValidator.RialPerToman,
                m.FreeFromRial / ShopProductValidator.RialPerToman,
                m.IsPaidToCarrier,
                m.IsActive))
            .ToListAsync(ct));
    }

    public async Task<Result<ShippingMethodInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditShopSettings) is { IsSuccess: false } denied)
        {
            return Result.Failure<ShippingMethodInput>(denied.Error!);
        }

        if (await db.Set<ShippingMethod>().AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, ct) is not { } method)
        {
            return Result.Failure<ShippingMethodInput>(ShopErrors.ShippingNotFound);
        }

        return Result.Success(new ShippingMethodInput
        {
            Name = method.Name,
            Description = method.Description,
            PriceToman = (method.PriceRial / ShopProductValidator.RialPerToman).ToString("0", CultureInfo.InvariantCulture),
            FreeFromToman = (method.FreeFromRial / ShopProductValidator.RialPerToman)?.ToString("0", CultureInfo.InvariantCulture),
            IsPaidToCarrier = method.IsPaidToCarrier,
            IsActive = method.IsActive,
        });
    }

    /// <param name="id">Null for a new method, which goes to the end of the list.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The id of the method.</returns>
    public async Task<Result<Guid>> SaveAsync(Guid? id, ShippingMethodInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditShopSettings) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var validated = ShippingMethodValidator.Validate(input);
        if (!validated.IsSuccess)
        {
            return Result.Failure<Guid>(validated.Error!);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        ShippingMethod method;
        if (id is null)
        {
            method = new ShippingMethod();
            method.PlaceAt((await db.Set<ShippingMethod>().MaxAsync(m => (int?)m.SortOrder, ct) ?? 0) + 1);
            db.Add(method);
        }
        else if (await db.Set<ShippingMethod>().SingleOrDefaultAsync(m => m.Id == id, ct) is { } existing)
        {
            method = existing;
            if (!input.IsActive && await OnlineOrdering.NeedsAsync(db, method, ct))
            {
                return Result.Failure<Guid>(ShopErrors.ShippingNeeded.For(nameof(input.IsActive)));
            }
        }
        else
        {
            return Result.Failure<Guid>(ShopErrors.ShippingNotFound);
        }

        method.Apply(validated.Value);
        if (db.Entry(method).State != EntityState.Unchanged)
        {
            audit.Record(new AuditEntry(
                "ShippingMethod.Saved",
                nameof(ShippingMethod),
                method.Id,
                new Dictionary<string, string>
                {
                    ["name"] = method.Name,
                    ["priceRial"] = method.PriceRial.ToString("0", CultureInfo.InvariantCulture),
                    ["freeFromRial"] = method.FreeFromRial?.ToString("0", CultureInfo.InvariantCulture) ?? "-",
                    ["active"] = method.IsActive.ToString(),
                }));
        }

        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        return Result.Success(method.Id);
    }

    /// <summary>Puts it at a place of the list and moves the others.</summary>
    /// <param name="id">What to move.</param>
    /// <param name="place">Counted from 0; the nearest one there is.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> PlaceAsync(Guid id, int place, CancellationToken ct)
    {
        if (guard.Require(Permission.EditShopSettings) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        var methods = await Ordered(db.Set<ShippingMethod>()).ToListAsync(ct);
        var from = methods.FindIndex(m => m.Id == id);
        if (from < 0)
        {
            return Result.Failure(ShopErrors.ShippingNotFound);
        }

        var moved = methods[from];
        methods.RemoveAt(from);
        methods.Insert(Math.Clamp(place, 0, methods.Count), moved);
        for (var i = 0; i < methods.Count; i++)
        {
            methods[i].PlaceAt(i + 1);
        }

        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditShopSettings) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        if (await db.Set<ShippingMethod>().SingleOrDefaultAsync(m => m.Id == id, ct) is not { } method)
        {
            return Result.Failure(ShopErrors.ShippingNotFound);
        }

        if (await OnlineOrdering.NeedsAsync(db, method, ct))
        {
            return Result.Failure(ShopErrors.ShippingNeeded);
        }

        db.Remove(method);
        audit.Record(new AuditEntry(
            "ShippingMethod.Deleted", nameof(ShippingMethod), id, new Dictionary<string, string> { ["name"] = method.Name }));
        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static IOrderedQueryable<ShippingMethod> Ordered(IQueryable<ShippingMethod> methods) =>
        methods.OrderBy(m => m.SortOrder).ThenBy(m => m.Id);
}
