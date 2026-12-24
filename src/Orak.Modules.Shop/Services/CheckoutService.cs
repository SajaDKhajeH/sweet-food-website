using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Shop.Services;

/// <summary>Turns a cart into an order and reserves its stock (SHOP.md §4), for guests and for buyers who are signed in.</summary>
public sealed class CheckoutService(
    OrakDbContext db,
    ShopCartReader carts,
    CartPricer pricer,
    BuyerAddressService addresses,
    IClientIpHashProvider clientIp,
    ICacheInvalidationPublisher cache,
    IOptions<RateLimitOptions> limits,
    TimeProvider clock)
{
    public const int AccessTokenLength = 32;

    /// <summary>How long an order keeps its stock without a payment.</summary>
    public static readonly TimeSpan ReservationTime = TimeSpan.FromMinutes(30);

    /// <param name="cart">What to buy.</param>
    /// <param name="code">A discount code as typed; null for none.</param>
    /// <param name="buyer">Who is signed in; null for a guest.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Null when the cart is empty or something in it cannot be bought; the cart page says what.</returns>
    public async Task<CheckoutQuote?> QuoteAsync(ShopCart cart, string? code, SignedInBuyer? buyer, CancellationToken ct)
    {
        var lines = await carts.ListAsync(cart, ct);
        if (lines.Count == 0 || lines.Count < cart.Entries.Count || lines.Any(l => l.Problem != SaleQuantityProblem.None))
        {
            return null;
        }

        var methods = await db.Set<ShippingMethod>().AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.SortOrder).ThenBy(m => m.Id)
            .Select(m => new CheckoutShipping(
                m.Id,
                m.Name,
                m.Description,
                m.PriceRial / ShopProductValidator.RialPerToman,
                m.IsPaidToCarrier,
                m.FreeFromRial / ShopProductValidator.RialPerToman))
            .ToListAsync(ct);
        var price = await pricer.PriceAsync(lines, code, buyer, ct);
        methods = [.. methods.Select(m => m with { PriceToman = m.PriceFor(price.GoodsToman) })];
        if (price.HasFreeShipping)
        {
            methods = [.. methods.Select(m => m with { PriceToman = 0, DiscountToman = m.PriceToman })];
        }

        return new CheckoutQuote(price, methods, Fingerprint(price, methods));
    }

    /// <param name="checkoutId">Of the form. The same one never makes a second order.</param>
    /// <param name="cart">What to buy.</param>
    /// <param name="code">A discount code as typed; null for none.</param>
    /// <param name="seenFingerprint">Of the <see cref="CheckoutQuote"/> the buyer saw.</param>
    /// <param name="input">The form.</param>
    /// <param name="buyer">Who is signed in; null for a guest.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<CheckoutOutcome> PlaceAsync(
        Guid checkoutId,
        ShopCart cart,
        string? code,
        string? seenFingerprint,
        CheckoutInput input,
        SignedInBuyer? buyer,
        CancellationToken ct)
    {
        if (await FindPlacedAsync(checkoutId, ct) is { } placed)
        {
            return placed;
        }

        if (!await carts.IsOrderingEnabledAsync(ct) || await QuoteAsync(cart, code, buyer, ct) is not { } quote)
        {
            // The same form, sent twice at once, may have taken the last of it.
            return await FindPlacedAsync(checkoutId, ct) ?? new CheckoutOutcome(IsCartChanged: true);
        }

        var saved = input.AddressId is { } id && buyer is not null ? await addresses.FindAsync(buyer, id, ct) : null;
        var (recipient, errors) = CheckoutValidator.Validate(input, saved?.ToInput() ?? input);
        if (input.AddressId is not null && saved is null)
        {
            // Deleted meanwhile, or the session is over: the buyer chooses or types another one.
            errors[nameof(input.AddressId)] = ShopErrors.AddressNotFound;
        }

        var shipping = quote.ShippingMethods.FirstOrDefault(m => m.Id == input.ShippingMethodId);
        if (shipping is null)
        {
            errors[nameof(input.ShippingMethodId)] = ShopErrors.CheckoutShippingRequired;
        }

        // Only of those lines: nobody else is asked, and what is sent for them is not kept.
        var measures = quote.Price.Lines.Where(l => l.AskedMeasures.Count > 0).ToDictionary(
            l => l.VariantId,
            l => MeasureValues.Read(
                l.AskedMeasures,
                measure => input.Measures.GetValueOrDefault(CheckoutInput.MeasureKey(l.VariantId, measure)),
                (measure, error) => errors[CheckoutInput.MeasureField(l.VariantId, measure)] = error));

        var isPriceChanged = quote.Fingerprint != seenFingerprint;
        if (isPriceChanged || shipping is null || errors.Count > 0)
        {
            return new CheckoutOutcome(IsPriceChanged: isPriceChanged, Errors: errors);
        }

        if (await HoldsTooMuchAsync(recipient.Mobile, ct))
        {
            errors[saved is null ? nameof(input.Mobile) : nameof(input.AddressId)] = ShopErrors.TooManyUnpaidOrders;
            return await FindPlacedAsync(checkoutId, ct) ?? new CheckoutOutcome(Errors: errors);
        }

        var codeProblem = CodeProblem.None;
        var order = await OrderPlacement.StoreAsync(
            db,
            cache,
            () => Create(checkoutId, quote, recipient, measures, shipping, buyer),
            async placed =>
            {
                if (placed.CodeDiscountId is { } used
                    && (codeProblem = await pricer.TakeAsync(used, placed.Mobile, buyer, ct)) != CodeProblem.None)
                {
                    return false;
                }

                if (saved is not null)
                {
                    await addresses.UseAsync(buyer!, saved.Id, ct);
                }
                else if (buyer is not null && input.SaveAddress)
                {
                    await addresses.RememberAsync(buyer, recipient, ct);
                }

                return true;
            },
            ct);
        return order is not null
            ? new CheckoutOutcome(order.AccessToken)
            : await FindPlacedAsync(checkoutId, ct)
                ?? new CheckoutOutcome(IsCartChanged: codeProblem == CodeProblem.None, CodeProblem: codeProblem);
    }

    /// <summary>
    /// An order takes stock before it is paid, so without an end to them one visitor could keep the shop empty for nothing.
    /// </summary>
    private async Task<bool> HoldsTooMuchAsync(string mobile, CancellationToken ct)
    {
        var (now, address) = (clock.GetUtcNow(), clientIp.GetIpHash());
        var unpaid = db.Set<Order>()
            .Where(o => o.Status == OrderStatus.PendingPayment && o.Source == OrderSource.Site && o.ReservedUntil > now);
        return await unpaid.CountAsync(o => o.Mobile == mobile, ct) >= limits.Value.UnpaidOrdersPerMobile
            || (address is not null && await unpaid.CountAsync(o => o.IpHash == address, ct) >= limits.Value.UnpaidOrdersPerIp);
    }

    private Order Create(
        Guid checkoutId,
        CheckoutQuote quote,
        OrderRecipient recipient,
        Dictionary<Guid, MeasureValues> measures,
        CheckoutShipping shipping,
        SignedInBuyer? buyer)
    {
        const int rial = ShopProductValidator.RialPerToman;
        var now = clock.GetUtcNow();
        var discount = quote.Price.Discount;

        // A code that takes nothing off is not used up.
        var code = discount?.Code is not null || shipping.DiscountToman > 0 ? quote.Price.Code!.Text : null;
        return Order.Place(
            checkoutId,
            ReferenceCode.Create(OrderPlacement.CodePrefix, TehranTime.DayOf(now)),
            RandomNumberGenerator.GetHexString(AccessTokenLength, lowercase: true),
            recipient,
            new ShippingMethodValues(
                shipping.Name, shipping.Description, shipping.PriceToman * rial, shipping.IsPaidToCarrier, IsActive: true),
            quote.Price.Lines.Select((l, index) => OrderLine.Of(
                index + 1,
                l.ProductId,
                l.VariantId,
                l.ProductName,
                l.ColorName,
                l.SizeName,
                l.SaleUnit,
                l.PriceToman * rial,
                l.Quantity,
                l.TotalToman * rial,
                l.Price.ListToman * rial,
                l.Price.At(l.Quantity).DiscountId,
                (discount?.Shares[index] ?? 0) * rial,
                measures.GetValueOrDefault(l.VariantId)?.ToString())),
            now + ReservationTime,
            clientIp.GetIpHash(),
            buyer?.Id,
            discounts: new OrderDiscounts(
                code is null ? null : quote.Price.Code!.Id,
                code,
                discount is { Code: null } ? discount.Id : null,
                discount is { Code: null } ? discount.Name : null,
                shipping.DiscountToman * rial),
            restRial: quote.Price.RestToman * rial);
    }

    private async Task<CheckoutOutcome?> FindPlacedAsync(Guid checkoutId, CancellationToken ct) =>
        await db.Set<Order>().Where(o => o.CheckoutId == checkoutId).Select(o => o.AccessToken).SingleOrDefaultAsync(ct)
            is { } token
            ? new CheckoutOutcome(token)
            : null;

    private static string Fingerprint(CartPrice price, IEnumerable<CheckoutShipping> methods)
    {
        var parts = price.Lines.Select(l => string.Create(CultureInfo.InvariantCulture, $"{l.VariantId:N}:{l.Quantity:0.##}:{l.PriceToman:0}"))
            .Append(string.Create(CultureInfo.InvariantCulture, $"{price.Discount?.Id:N}:{price.Discount?.AmountToman:0}:{price.RestToman:0}"))
            .Concat(methods.Select(m => string.Create(CultureInfo.InvariantCulture, $"{m.Id:N}:{m.PriceToman:0}:{m.IsPaidToCarrier}")));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', parts))));
    }
}
