using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Orders that the staff writes down for somebody on the phone or in the shop, so that the stock of the site stays right
/// (SHOP.md §4). Their payment may be noted by hand (ADR-0020).
/// </summary>
public sealed class ManualOrderService(
    OrakDbContext db,
    PaymentService payments,
    OrderMessages messages,
    IPermissionGuard guard,
    IAuditService audit,
    ICacheInvalidationPublisher cache,
    TimeProvider clock)
{
    public const int MaxLines = 50;
    public const int MaxReservedDays = 7;

    /// <summary>Key in the details of a validation error: the property that caused it, or <see cref="LineField"/>.</summary>
    public const string ErrorField = ShopErrors.Field;

    /// <summary>More than this nobody reads through. One more is found, to tell that there are others.</summary>
    public const int ShownProducts = 20;

    /// <summary>How an error names a property of the line at an index of the form.</summary>
    public static string LineField(int index, string property) => $"{nameof(ManualOrderInput.Lines)}-{index}-{property}";

    /// <param name="search">Part of the name of a product, a colour or a size.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Colours with stock, also of products that are not on the site.</returns>
    public async Task<Result<IReadOnlyList<ManualOrderProduct>>> SearchAsync(string? search, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<ManualOrderProduct>>(denied.Error!);
        }

        var words = PersianText.Normalize(search).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(5);
        var found = Sellable().Where(x => x.Variant.StockQuantity > 0);
        foreach (var word in words)
        {
            found = found.Where(x => x.Product.Name.Contains(word)
                || (x.Variant.ColorName != null && x.Variant.ColorName.Contains(word))
                || x.Variant.SizeName == word);
        }

        var live = await LiveDiscountsAsync(ct);
        var rows = await found
            .OrderBy(x => x.Product.Name).ThenBy(x => x.Product.Id).ThenBy(x => x.Variant.SortOrder)
            .Take(ShownProducts + 1)
            .Select(x => new
            {
                x.Variant.Id,
                x.Variant.ColorName,
                x.Variant.SizeName,
                x.Variant.StockQuantity,
                x.Product.Name,
                x.Product.SaleUnit,
                x.Product.UnitPriceRial,
                x.Product.CategoryId,
                ProductId = x.Product.Id,
                x.Product.AskedMeasures,
                x.Product.SewingExtraRial,
            })
            .ToListAsync(ct);
        return Result.Success<IReadOnlyList<ManualOrderProduct>>(
        [
            .. rows.Select(r => new ManualOrderProduct(
                r.Id,
                r.Name,
                r.ColorName,
                r.SizeName,
                r.SaleUnit,
                DiscountMath.PriceOf(
                    Deposit.ListPriceRial(r.UnitPriceRial, r.SewingExtraRial, r.SizeName) / ShopProductValidator.RialPerToman,
                    r.ProductId,
                    r.CategoryId,
                    r.SaleUnit,
                    live),
                r.StockQuantity,
                r.SizeName == SizeNames.MadeToMeasure ? MeasureValues.In(r.AskedMeasures) : [])),
        ]);
    }

    /// <returns>What the buyer pays at once for what is sewn to measure, in percent; null while the shop takes no deposits.</returns>
    public async Task<Result<int?>> FindDepositAsync(CancellationToken ct) =>
        guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied
            ? Result.Failure<int?>(denied.Error!)
            : Result.Success(await DepositPercentAsync(ct));

    /// <param name="lines">What is sold, with the price of each line.</param>
    /// <param name="percent">From <see cref="FindDepositAsync"/>.</param>
    /// <returns>What of it is paid later.</returns>
    public static decimal RestOf(IEnumerable<(string? SizeName, decimal TotalToman)> lines, int? percent) => Deposit.RestToman(lines, percent);

    public async Task<Result<IReadOnlyList<CheckoutShipping>>> ListShippingAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<CheckoutShipping>>(denied.Error!);
        }

        return Result.Success<IReadOnlyList<CheckoutShipping>>(await db.Set<ShippingMethod>().AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.SortOrder).ThenBy(m => m.Id)
            .Select(m => new CheckoutShipping(
                m.Id,
                m.Name,
                m.Description,
                m.PriceRial / ShopProductValidator.RialPerToman,
                m.IsPaidToCarrier,
                m.FreeFromRial / ShopProductValidator.RialPerToman))
            .ToListAsync(ct));
    }

    /// <param name="formId">The same one never makes a second order.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The id of the order, or every problem, each with its <see cref="ErrorField"/>.</returns>
    public async Task<Result<Guid>> PlaceAsync(Guid formId, ManualOrderInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        db.ChangeTracker.Clear();
        if (await FindPlacedAsync(formId, ct) is { } placed)
        {
            return Result.Success(placed);
        }

        if (input.Lines.Count is 0 or > MaxLines || input.Source is not (OrderSource.Phone or OrderSource.InStore))
        {
            return Result.Failure<Guid>(ShopErrors.OrderEmpty);
        }

        var errors = new Dictionary<string, Error>();
        var lines = await ReadLinesAsync(input, errors, ct);
        var isInStore = input.Source == OrderSource.InStore;
        var recipient = ReadRecipient(input, isInStore, errors);
        var shipping = isInStore ? new ShippingMethodValues(string.Empty, null, 0, false, true) : await FindShippingAsync(input, lines, ct);
        if (shipping is null)
        {
            errors[nameof(input.ShippingMethodId)] = ShopErrors.CheckoutShippingRequired;
        }

        var isPaid = isInStore || input.IsPaid;
        var reference = ReadReference(input.PaymentReference, errors);
        if (isPaid && (input.PaymentMethod is not { } typed || !Enum.IsDefined(typed)))
        {
            errors[nameof(input.PaymentMethod)] = ShopErrors.PaymentMethodRequired;
        }

        if (errors.Count > 0)
        {
            return Result.Failure<Guid>(CheckoutValidator.Join(errors));
        }

        var rest = Deposit.RestToman(
            lines.Select(l => (l.SizeName, SaleQuantity.TotalToman(l.PriceToman, l.Quantity))),
            input.TakesDeposit && !isInStore ? await DepositPercentAsync(ct) : null);
        var now = clock.GetUtcNow();
        var order = await OrderPlacement.StoreAsync(
            db,
            cache,
            () => Create(formId, input, recipient, shipping!, lines, rest, isPaid, now),
            async order =>
            {
                audit.Record(new AuditEntry(
                    "Order.Placed",
                    nameof(Order),
                    order.Id,
                    new Dictionary<string, string> { ["code"] = order.ReferenceCode, ["source"] = order.Source.ToString() }));
                if (!isPaid)
                {
                    return true;
                }

                db.Add(OrderPayment.ByHand(order.Id, input.PaymentMethod!.Value, reference, order.FirstPaymentRial, now));
                db.Add(new OrderEvent(order.Id, OrderEventKind.Paid));
                if (isInStore)
                {
                    db.Add(new OrderEvent(order.Id, OrderEventKind.Delivered));
                    return true;
                }

                await db.SaveChangesAsync(ct);
                await messages.AddPaidAsync(order.Id, notifiesOwner: false, ct);
                return true;
            },
            ct);
        return order is not null ? Result.Success(order.Id)
            : await FindPlacedAsync(formId, ct) is { } same ? Result.Success(same)
            : Result.Failure<Guid>(ShopErrors.OrderStockGone);
    }

    /// <summary>Notes that the buyer paid an order of the staff outside the gateway.</summary>
    /// <param name="orderId">Of the order.</param>
    /// <param name="method">How.</param>
    /// <param name="reference">Of the transfer or the receipt, if there is one.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>A failure, too, when it expired and its stock is gone.</returns>
    public async Task<Result> RecordPaymentAsync(
        Guid orderId, ManualPaymentMethod? method, string? reference, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var (how, number, errors) = ReadPayment(method, reference);
        if (errors.Count > 0)
        {
            return Result.Failure(CheckoutValidator.Join(errors));
        }

        return await payments.TryPayByHandAsync(orderId, how, number, ct)
            ? Result.Success()
            : Result.Failure(ShopErrors.OrderStockGone);
    }

    /// <summary>Notes that the rest after a deposit arrived outside the gateway, for an order of any source (ADR-0026).</summary>
    /// <param name="orderId">Of the order.</param>
    /// <param name="amountToman">What the staff saw as the rest.</param>
    /// <param name="method">How.</param>
    /// <param name="reference">Of the transfer or the receipt, if there is one.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>A failure, too, when something else is owed by now.</returns>
    public async Task<Result> RecordRestAsync(
        Guid orderId, decimal amountToman, ManualPaymentMethod? method, string? reference, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var (how, number, errors) = ReadPayment(method, reference);
        if (errors.Count > 0)
        {
            return Result.Failure(CheckoutValidator.Join(errors));
        }

        return await payments.TryPayRestByHandAsync(orderId, amountToman * ShopProductValidator.RialPerToman, how, number, ct)
            ? Result.Success()
            : Result.Failure(ShopErrors.RestChanged);
    }

    private static (ManualPaymentMethod Method, string? Reference, Dictionary<string, Error> Errors) ReadPayment(
        ManualPaymentMethod? method, string? reference)
    {
        var errors = new Dictionary<string, Error>();
        var number = ReadReference(reference, errors);
        if (method is not { } how || !Enum.IsDefined(how))
        {
            how = default;
            errors[nameof(ManualOrderInput.PaymentMethod)] = ShopErrors.PaymentMethodRequired;
        }

        return (how, number, errors);
    }

    private static Order Create(
        Guid formId,
        ManualOrderInput input,
        OrderRecipient recipient,
        ShippingMethodValues shipping,
        IReadOnlyList<Line> lines,
        decimal restToman,
        bool isPaid,
        DateTimeOffset now)
    {
        var order = Order.Place(
            formId,
            ReferenceCode.Create(OrderPlacement.CodePrefix, TehranTime.DayOf(now)),
            RandomNumberGenerator.GetHexString(CheckoutService.AccessTokenLength, lowercase: true),
            recipient,
            shipping,
            lines.Select((l, index) => OrderLine.Of(
                index + 1,
                l.ProductId,
                l.VariantId,
                l.ProductName,
                l.ColorName,
                l.SizeName,
                l.SaleUnit,
                l.PriceToman * ShopProductValidator.RialPerToman,
                l.Quantity,
                SaleQuantity.TotalToman(l.PriceToman, l.Quantity) * ShopProductValidator.RialPerToman,
                l.ListPriceToman * ShopProductValidator.RialPerToman,
                l.DiscountId,
                measures: l.Measures)),
            isPaid ? now : now.AddDays(Math.Clamp(input.ReservedDays, 1, MaxReservedDays)),
            ipHash: null,
            buyerId: null,
            input.Source,
            restRial: restToman * ShopProductValidator.RialPerToman);
        if (isPaid)
        {
            order.PayAtOnce(now);
        }

        return order;
    }

    private static OrderRecipient ReadRecipient(ManualOrderInput input, bool isInStore, Dictionary<string, Error> errors)
    {
        var (recipient, problems) = CheckoutValidator.Validate(input.Recipient);
        if (isInStore)
        {
            // Nothing is sent. A name or a number may be there, and a number has to be right: its holder sees the order.
            recipient = new OrderRecipient(
                recipient.FullName,
                string.IsNullOrWhiteSpace(input.Recipient.Mobile) ? string.Empty : recipient.Mobile,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                null);
            problems = problems
                .Where(p => (p.Key == nameof(RecipientInput.Mobile) && !string.IsNullOrWhiteSpace(input.Recipient.Mobile))
                    || (p.Key == nameof(RecipientInput.FullName) && p.Value == ShopErrors.TextTooLong))
                .ToDictionary();
        }

        foreach (var (field, error) in problems)
        {
            errors[field] = error;
        }

        var note = PersianText.Normalize(input.Note);
        if (note.Length > RecipientInput.TextMaxLength)
        {
            errors[nameof(input.Note)] = ShopErrors.TextTooLong;
        }

        return recipient with { Note = note.Length == 0 ? null : note };
    }

    private static string? ReadReference(string? text, Dictionary<string, Error> errors)
    {
        var reference = PersianText.Normalize(text);
        if (reference.Length > OrderService.TrackingCodeMaxLength)
        {
            errors[nameof(ManualOrderInput.PaymentReference)] = ShopErrors.TextTooLong;
        }

        return reference.Length == 0 ? null : reference;
    }

    private async Task<IReadOnlyList<Line>> ReadLinesAsync(ManualOrderInput input, Dictionary<string, Error> errors, CancellationToken ct)
    {
        var ids = input.Lines.Select(l => l.VariantId).Distinct().ToList();
        var variants = await Sellable().Where(x => ids.Contains(x.Variant.Id))
            .Select(x => new
            {
                x.Variant.Id,
                x.Variant.ColorName,
                x.Variant.SizeName,
                x.Variant.StockQuantity,
                ProductId = x.Product.Id,
                x.Product.CategoryId,
                x.Product.Name,
                x.Product.SaleUnit,
                x.Product.UnitPriceRial,
                x.Product.AskedMeasures,
                x.Product.SewingExtraRial,
            })
            .ToDictionaryAsync(v => v.Id, ct);
        var live = await LiveDiscountsAsync(ct);

        // Another price is money given away, like a refund.
        var mayChangePrice = guard.IsAllowed(Permission.CancelOrders);
        var left = variants.ToDictionary(v => v.Key, v => v.Value.StockQuantity);
        var lines = new List<Line>();
        for (var i = 0; i < input.Lines.Count; i++)
        {
            var typed = input.Lines[i];
            var quantityField = LineField(i, nameof(typed.Quantity));
            if (!variants.TryGetValue(typed.VariantId, out var variant))
            {
                errors[quantityField] = ShopErrors.OrderStockGone;
                continue;
            }

            if (!SaleQuantity.TryParse(typed.Quantity, out var quantity) || quantity == 0)
            {
                errors[quantityField] = ShopErrors.QuantityInvalid;
            }
            else if (variant.SaleUnit == SaleUnit.Piece && !decimal.IsInteger(quantity))
            {
                errors[quantityField] = ShopErrors.QuantityNotWhole;
            }
            else if ((left[variant.Id] -= quantity) < 0)
            {
                errors[quantityField] = ShopErrors.OrderStockGone;
            }

            var ofSite = DiscountMath.PriceOf(
                Deposit.ListPriceRial(variant.UnitPriceRial, variant.SewingExtraRial, variant.SizeName) / ShopProductValidator.RialPerToman,
                variant.ProductId,
                variant.CategoryId,
                variant.SaleUnit,
                live);
            var step = ofSite.At(quantity);
            var price = step.Toman;
            if (mayChangePrice && !string.IsNullOrWhiteSpace(typed.PriceToman)
                && (!PersianNumber.TryParse(typed.PriceToman, out price)
                    || price is <= 0 or > ShopProductValidator.MaxPriceToman
                    || !decimal.IsInteger(price)))
            {
                errors[LineField(i, nameof(typed.PriceToman))] = ShopErrors.PriceInvalid;
            }

            var place = i;
            var measures = variant.SizeName == SizeNames.MadeToMeasure
                ? MeasureValues.Read(
                    MeasureValues.In(variant.AskedMeasures),
                    measure => typed.Measures.GetValueOrDefault(measure),
                    (measure, error) => errors[LineField(place, $"{nameof(typed.Measures)}-{measure}")] = error)
                : null;

            // A price that was agreed on is no discount of the shop: there is nothing to cross out.
            var isOfSite = price == step.Toman;
            lines.Add(new Line(
                variant.ProductId,
                variant.Id,
                variant.Name,
                variant.ColorName,
                variant.SizeName,
                variant.SaleUnit,
                isOfSite ? ofSite.ListToman : price,
                price,
                quantity,
                isOfSite ? step.DiscountId : null,
                measures?.ToString()));
        }

        return lines;
    }

    private async Task<ShippingMethodValues?> FindShippingAsync(
        ManualOrderInput input, IEnumerable<Line> lines, CancellationToken ct) =>
        await db.Set<ShippingMethod>().AsNoTracking().SingleOrDefaultAsync(m => m.Id == input.ShippingMethodId && m.IsActive, ct)
            is { } method
            ? new ShippingMethodValues(
                method.Name,
                method.Description,
                lines.Sum(l => SaleQuantity.TotalToman(l.PriceToman, l.Quantity)) * ShopProductValidator.RialPerToman >= method.FreeFromRial
                    ? 0
                    : method.PriceRial,
                method.IsPaidToCarrier,
                true)
            : null;

    private Task<int?> DepositPercentAsync(CancellationToken ct) =>
        db.Set<ShopSettings>().Select(s => s.DepositPercent).SingleOrDefaultAsync(ct);

    /// <summary>Read each time: the context lives as long as the page of the staff.</summary>
    private async Task<IReadOnlyList<DiscountRule>> LiveDiscountsAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return [.. (await DiscountReader.ReadAsync(db, now, ct)).Where(r => r.IsLive(now))];
    }

    private IQueryable<SellableVariant> Sellable() =>
        from variant in db.Set<ShopProductVariant>().AsNoTracking()
        join product in db.Set<ShopProduct>().AsNoTracking() on variant.ProductId equals product.Id
        where variant.IsActive && product.Status != PublishStatus.Archived
        select new SellableVariant { Variant = variant, Product = product };

    private async Task<Guid?> FindPlacedAsync(Guid formId, CancellationToken ct) =>
        await db.Set<Order>().Where(o => o.CheckoutId == formId).Select(o => (Guid?)o.Id).SingleOrDefaultAsync(ct);

    private sealed record Line(
        Guid ProductId,
        Guid VariantId,
        string ProductName,
        string? ColorName,
        string? SizeName,
        SaleUnit SaleUnit,
        decimal ListPriceToman,
        decimal PriceToman,
        decimal Quantity,
        Guid? DiscountId,
        string? Measures);

    private sealed class SellableVariant
    {
        public required ShopProductVariant Variant { get; init; }

        public required ShopProduct Product { get; init; }
    }
}
