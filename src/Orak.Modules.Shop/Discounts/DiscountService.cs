using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Time;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Discounts;

/// <summary>The discounts of the shop (F-SHP-48). For the owner only: they give money away (SECURITY.md §3).</summary>
public sealed class DiscountService(
    OrakDbContext db, IPermissionGuard guard, IAuditService audit, ICacheInvalidationPublisher cache, TimeProvider clock, TenantModules modules)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    private const int Rial = ShopProductValidator.RialPerToman;

    /// <summary>The goods of the example when the discount names no amount.</summary>
    private const decimal ExampleToman = 1_000_000;

    /// <summary>What a new discount for a quantity counts in this shop. A shop without fabric has no other unit.</summary>
    public SaleUnit UsualUnit => modules.Lacks(VerticalModule.Fabric) ? SaleUnit.Piece : SaleUnit.Metre;

    /// <returns>What counts now first, then what is to come, then the rest; the newest of each first.</returns>
    public async Task<Result<IReadOnlyList<DiscountItem>>> ListAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditDiscounts) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<DiscountItem>>(denied.Error!);
        }

        var stored = await db.Set<Discount>().AsNoTracking().AsSplitQuery().Include(d => d.Tiers).Include(d => d.Targets).ToListAsync(ct);
        var categoryIds = stored.SelectMany(d => d.Targets).Select(t => t.CategoryId).OfType<Guid>().Distinct().ToList();
        var productIds = stored.SelectMany(d => d.Targets).Select(t => t.ProductId).OfType<Guid>().Distinct().ToList();
        var names = (await db.Set<ShopCategory>().Where(c => categoryIds.Contains(c.Id)).Select(c => new { c.Id, c.Name }).ToListAsync(ct))
            .Concat(await db.Set<ShopProduct>().Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.Name }).ToListAsync(ct))
            .ToDictionary(x => x.Id, x => x.Name);
        var uses = await ReadUsesAsync(ct);
        var now = clock.GetUtcNow();
        return Result.Success<IReadOnlyList<DiscountItem>>(
        [
            .. stored.Select(d =>
                {
                    var (orders, sales) = uses.GetValueOrDefault(d.Id);
                    return (d.CreatedAt, Item: new DiscountItem(
                        d.Id,
                        d.Kind,
                        d.Name,
                        StateOf(d, orders, now),
                        d.ValueKind,
                        d.ValueKind == DiscountValueKind.Amount ? d.Value / Rial : d.Value,
                        d.MaxAmountRial / Rial,
                        d.MinGoodsRial / Rial,
                        d.Scope,
                        [.. d.Targets.Select(t => names.GetValueOrDefault(t.CategoryId ?? t.ProductId!.Value)).OfType<string>().Order(StringComparer.CurrentCulture)],
                        d.SaleUnit,
                        [.. d.Tiers.OrderBy(t => t.FromQuantity).Select(t => (t.FromQuantity, t.Percent))],
                        d.StartsAt,
                        d.EndsAt,
                        d.Code,
                        d.MaxUses,
                        orders,
                        sales / Rial));
                })
                .OrderBy(x => x.Item.State).ThenByDescending(x => x.CreatedAt).ThenBy(x => x.Item.Id).Select(x => x.Item),
        ]);
    }

    public async Task<Result<DiscountForm>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditDiscounts) is { IsSuccess: false } denied)
        {
            return Result.Failure<DiscountForm>(denied.Error!);
        }

        if (await db.Set<Discount>().AsNoTracking().AsSplitQuery().Include(d => d.Tiers).Include(d => d.Targets)
            .SingleOrDefaultAsync(d => d.Id == id, ct) is not { } stored)
        {
            return Result.Failure<DiscountForm>(ShopErrors.DiscountNotFound);
        }

        var (startDate, startTime) = Write(stored.StartsAt, isEnd: false);
        var (endDate, endTime) = Write(stored.EndsAt, isEnd: true);
        var uses = stored.MaxUses is null ? 0 : await CartPricer.Counting(db.Set<Order>()).CountAsync(o => o.CodeDiscountId == id, ct);
        return Result.Success(new DiscountForm(
            new DiscountInput
            {
                Kind = stored.Kind,
                Name = stored.Name,
                ValueKind = stored.ValueKind,
                Percent = stored.ValueKind == DiscountValueKind.Percent ? Number(stored.Value) : null,
                AmountToman = stored.ValueKind == DiscountValueKind.Amount ? Number(stored.Value / Rial) : null,
                MaxAmountToman = Number(stored.MaxAmountRial / Rial),
                MinGoodsToman = Number(stored.MinGoodsRial / Rial),
                SaleUnit = stored.SaleUnit ?? UsualUnit,
                Tiers = [.. stored.Tiers.OrderBy(t => t.FromQuantity)
                    .Select(t => new DiscountTierInput { From = Number(t.FromQuantity), Percent = Number(t.Percent) })],
                Scope = stored.Scope,
                CategoryIds = [.. stored.Targets.Select(t => t.CategoryId).OfType<Guid>()],
                ProductIds = [.. stored.Targets.Select(t => t.ProductId).OfType<Guid>()],
                StartDate = startDate,
                StartTime = startTime,
                EndDate = endDate,
                EndTime = endTime,
                IsActive = stored.IsActive,
                Code = stored.Code,
                MaxUses = Number(stored.MaxUses),
                MaxUsesPerBuyer = Number(stored.MaxUsesPerBuyer),
                IsFirstPurchaseOnly = stored.IsFirstPurchaseOnly,
                BuyerMobile = stored.BuyerMobile,
                IncludesDiscounted = stored.IncludesDiscounted,
            },
            StateOf(stored, uses, clock.GetUtcNow()),
            await HasOrdersAsync(id, ct)));
    }

    public async Task<Result<DiscountChoices>> ListChoicesAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditDiscounts) is { IsSuccess: false } denied)
        {
            return Result.Failure<DiscountChoices>(denied.Error!);
        }

        return Result.Success(new DiscountChoices(
            await db.Set<ShopCategory>().Where(c => c.Status != PublishStatus.Archived)
                .OrderBy(c => c.Name).Select(c => new DiscountChoice(c.Id, c.Name)).ToListAsync(ct),
            await db.Set<ShopProduct>().Where(p => p.Status != PublishStatus.Archived)
                .OrderBy(p => p.Name).Select(p => new DiscountChoice(p.Id, p.Name)).ToListAsync(ct)));
    }

    /// <returns>Null while the form cannot be stored for another reason than its name, code or dates.</returns>
    public async Task<Result<DiscountPreview?>> PreviewAsync(DiscountInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditDiscounts) is { IsSuccess: false } denied)
        {
            return Result.Failure<DiscountPreview?>(denied.Error!);
        }

        var validated = DiscountValidator.Validate(input);
        if (validated.Error is { } error && error.Others.Prepend(error).Any(e => !IsBesideThePoint(e)))
        {
            return Result.Success<DiscountPreview?>(null);
        }

        // The rest of the form is right, so the values are read once more with something in the fields that do not matter.
        var values = validated.IsSuccess ? validated.Value : DiscountValidator.Validate(Completed(input)).Value;
        var discount = Discount.Of(input.Kind);
        Fill(discount, values);
        var rule = DiscountRule.Of(discount);
        var products = (await ShopCatalogReader.Published(db)
                .OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)
                .Select(p => new { p.Id, p.CategoryId, p.Name, p.SaleUnit, Toman = p.UnitPriceRial / Rial })
                .ToListAsync(ct))
            .Where(p => rule.IsFor(p.Id, p.CategoryId) && (rule.SaleUnit is null || rule.SaleUnit == p.SaleUnit))
            .Select(p => (Product: p, Price: DiscountMath.PriceOf(p.Toman, p.Id, p.CategoryId, p.SaleUnit, [rule])))
            .ToList();
        if (input.Kind is DiscountKind.Cart or DiscountKind.Code)
        {
            var goods = Math.Max(rule.MinGoodsToman ?? 0, ExampleToman);
            var first = products.FirstOrDefault().Product;
            return Result.Success<DiscountPreview?>(new DiscountPreview(
                products.Count, products.Count, first?.Name, first?.SaleUnit ?? UsualUnit, null, goods, DiscountMath.AmountOf(rule, goods)));
        }

        var reduced = products.Where(p => p.Price.IsOnSale || p.Price.HasTiers).ToList();
        var example = reduced.FirstOrDefault();
        return Result.Success<DiscountPreview?>(new DiscountPreview(
            products.Count, reduced.Count, example.Product?.Name, example.Product?.SaleUnit ?? UsualUnit, example.Price, 0, 0));
    }

    /// <param name="id">Null for a new one.</param>
    /// <param name="input">The form. The kind of one that is stored stays as it is.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The id of the discount.</returns>
    public async Task<Result<Guid>> SaveAsync(Guid? id, DiscountInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditDiscounts) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var discount = id is null
            ? Enum.IsDefined(input.Kind) ? Discount.Of(input.Kind) : null
            : await db.Set<Discount>().AsSplitQuery().Include(d => d.Tiers).Include(d => d.Targets).SingleOrDefaultAsync(d => d.Id == id, ct);
        if (discount is null)
        {
            return Result.Failure<Guid>(ShopErrors.DiscountNotFound);
        }

        input.Kind = discount.Kind;
        var validated = DiscountValidator.Validate(input);
        if (!validated.IsSuccess)
        {
            return Result.Failure<Guid>(validated.Error!);
        }

        if (validated.Value.SaleUnit is SaleUnit.Metre && modules.Lacks(VerticalModule.Fabric))
        {
            return Result.Failure<Guid>(ShopErrors.UnitInvalid.For(nameof(input.SaleUnit)));
        }

        var values = await WithKnownTargetsAsync(validated.Value, ct);
        if (values.Scope != DiscountScope.All && values.TargetIds.Count == 0)
        {
            return Result.Failure<Guid>(ShopErrors.DiscountTargetsRequired.For(
                values.Scope == DiscountScope.Categories ? nameof(input.CategoryIds) : nameof(input.ProductIds)));
        }

        if (await IsCodeTakenAsync(values.Code, discount.Id, ct))
        {
            return Result.Failure<Guid>(ShopErrors.DiscountCodeTaken.For(nameof(input.Code)));
        }

        Fill(discount, values);
        if (id is null)
        {
            db.Add(discount);
        }
        else
        {
            // They have ids already, which would be taken for those of stored rows.
            db.AddRange(discount.Tiers);
            db.AddRange(discount.Targets);
        }

        audit.Record(new AuditEntry("Discount.Saved", nameof(Discount), discount.Id, Describe(discount)));
        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (await IsCodeTakenAsync(values.Code, discount.Id, ct))
            {
                return Result.Failure<Guid>(ShopErrors.DiscountCodeTaken.For(nameof(input.Code)));
            }

            throw;
        }

        return Result.Success(discount.Id);
    }

    /// <summary>Ends it at once; what was ordered with it stays as it is.</summary>
    public async Task<Result> EndAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditDiscounts) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        if (await db.Set<Discount>().Include(d => d.Tiers).SingleOrDefaultAsync(d => d.Id == id, ct) is not { } discount)
        {
            return Result.Failure(ShopErrors.DiscountNotFound);
        }

        discount.End(clock.GetUtcNow());
        audit.Record(new AuditEntry("Discount.Ended", nameof(Discount), discount.Id, Describe(discount)));
        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>For one that no order has.</summary>
    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditDiscounts) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        if (await db.Set<Discount>().Include(d => d.Tiers).SingleOrDefaultAsync(d => d.Id == id, ct) is not { } discount)
        {
            return Result.Failure(ShopErrors.DiscountNotFound);
        }

        if (await HasOrdersAsync(id, ct))
        {
            return Result.Failure(ShopErrors.DiscountUsed);
        }

        db.Remove(discount);
        audit.Record(new AuditEntry("Discount.Deleted", nameof(Discount), discount.Id, Describe(discount)));
        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Somebody ordered with it meanwhile: the database keeps it then.
            db.ChangeTracker.Clear();
            if (await HasOrdersAsync(id, ct))
            {
                return Result.Failure(ShopErrors.DiscountUsed);
            }

            throw;
        }

        return Result.Success();
    }

    private static DiscountState StateOf(Discount discount, int orders, DateTimeOffset now) =>
        discount.EndsAt <= now ? DiscountState.Ended
        : !discount.IsActive ? DiscountState.Off
        : discount.Kind == DiscountKind.Code && orders >= discount.MaxUses ? DiscountState.UsedUp
        : discount.StartsAt > now ? DiscountState.Scheduled
        : DiscountState.Live;

    private static void Fill(Discount discount, DiscountValues values)
    {
        discount.Apply(values);
        discount.Tiers.Clear();
        foreach (var (from, percent) in values.Tiers)
        {
            discount.Tiers.Add(DiscountTier.Of(from, percent));
        }

        discount.Targets.Clear();
        foreach (var target in values.TargetIds)
        {
            discount.Targets.Add(values.Scope == DiscountScope.Categories ? DiscountTarget.Category(target) : DiscountTarget.Product(target));
        }
    }

    private static bool IsBesideThePoint(Error error) => error.Details?.GetValueOrDefault(ErrorField)
        is nameof(DiscountInput.Name) or nameof(DiscountInput.Code) or nameof(DiscountInput.BuyerMobile)
            or nameof(DiscountInput.StartDate) or nameof(DiscountInput.StartTime)
            or nameof(DiscountInput.EndDate) or nameof(DiscountInput.EndTime)
            or nameof(DiscountInput.MaxUses) or nameof(DiscountInput.MaxUsesPerBuyer);

    private static DiscountInput Completed(DiscountInput input) => new()
    {
        Kind = input.Kind,
        Name = nameof(Discount),
        Code = nameof(Discount),
        ValueKind = input.ValueKind,
        Percent = input.Percent,
        AmountToman = input.AmountToman,
        MaxAmountToman = input.MaxAmountToman,
        MinGoodsToman = input.MinGoodsToman,
        SaleUnit = input.SaleUnit,
        Tiers = input.Tiers,
        Scope = input.Scope,
        CategoryIds = input.CategoryIds,
        ProductIds = input.ProductIds,
    };

    private static string? Number(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>As the form reads it back. The end of a day is written as that day without a time.</summary>
    private static (string? Date, string? Time) Write(DateTimeOffset? moment, bool isEnd)
    {
        if (moment is not { } at)
        {
            return (null, null);
        }

        var local = TehranTime.Of(at);
        var day = DateOnly.FromDateTime(local);
        return local.TimeOfDay == TimeSpan.Zero
            ? (JalaliDate.Format(isEnd ? day.AddDays(-1) : day), null)
            : (JalaliDate.Format(day), local.ToString("HH:mm", CultureInfo.InvariantCulture));
    }

    /// <summary>Of each discount, the orders that have it and what was paid for the goods, in Rial.</summary>
    private async Task<Dictionary<Guid, (int Orders, decimal SalesRial)>> ReadUsesAsync(CancellationToken ct)
    {
        var orders = CartPricer.Counting(db.Set<Order>());
        var byCode = await orders.Where(o => o.CodeDiscountId != null).GroupBy(o => o.CodeDiscountId!.Value)
            .Select(g => new { g.Key, Orders = g.Count(), Rial = g.Sum(o => o.PaidAt == null ? 0 : o.ItemsTotalRial - o.DiscountRial) }).ToListAsync(ct);
        var byCart = await orders.Where(o => o.CartDiscountId != null).GroupBy(o => o.CartDiscountId!.Value)
            .Select(g => new { g.Key, Orders = g.Count(), Rial = g.Sum(o => o.PaidAt == null ? 0 : o.ItemsTotalRial - o.DiscountRial) }).ToListAsync(ct);
        var byLine = await (
            from line in db.Set<OrderLine>()
            join order in orders on line.OrderId equals order.Id
            where line.DiscountId != null
            group new { line, order } by line.DiscountId!.Value into g
            select new
            {
                g.Key,
                Orders = g.Select(x => x.order.Id).Distinct().Count(),
                Rial = g.Sum(x => x.order.PaidAt == null ? 0 : x.line.LineTotalRial - x.line.OrderDiscountRial),
            }).ToListAsync(ct);
        return byCode.Concat(byCart).Concat(byLine).ToDictionary(x => x.Key, x => (x.Orders, x.Rial));
    }

    private async Task<bool> HasOrdersAsync(Guid id, CancellationToken ct) =>
        await db.Set<Order>().AnyAsync(o => o.CodeDiscountId == id || o.CartDiscountId == id, ct)
        || await db.Set<OrderLine>().AnyAsync(l => l.DiscountId == id, ct);

    private async Task<bool> IsCodeTakenAsync(string? code, Guid id, CancellationToken ct) =>
        code is not null && await db.Set<Discount>().AnyAsync(d => d.Code == code && d.Id != id, ct);

    /// <summary>Leaves out what was deleted meanwhile, or never was in this shop.</summary>
    private async Task<DiscountValues> WithKnownTargetsAsync(DiscountValues values, CancellationToken ct) => values.Scope switch
    {
        DiscountScope.Categories => values with
        {
            TargetIds = await db.Set<ShopCategory>().Where(c => values.TargetIds.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct),
        },
        DiscountScope.Products => values with
        {
            TargetIds = await db.Set<ShopProduct>().Where(p => values.TargetIds.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct),
        },
        _ => values,
    };

    /// <summary>Without the number a code is for: that is personal data.</summary>
    private static Dictionary<string, string> Describe(Discount discount) => new()
    {
        ["name"] = discount.Name,
        ["kind"] = discount.Kind.ToString(),
        ["value"] = discount.Kind == DiscountKind.Quantity
            ? string.Join(' ', discount.Tiers.OrderBy(t => t.FromQuantity).Select(t => $"{Number(t.FromQuantity)}:{Number(t.Percent)}"))
            : $"{discount.ValueKind} {Number(discount.Value) ?? "-"}",
        ["code"] = discount.Code ?? "-",
        ["active"] = discount.IsActive.ToString(),
        ["startsAt"] = discount.StartsAt?.ToString("O", CultureInfo.InvariantCulture) ?? "-",
        ["endsAt"] = discount.EndsAt?.ToString("O", CultureInfo.InvariantCulture) ?? "-",
    };
}
