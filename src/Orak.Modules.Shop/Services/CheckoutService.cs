using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Shop.Services;

/// <summary>Turns a cart into an order and reserves its stock (SHOP.md §4), for guests and for buyers who are signed in.</summary>
public sealed class CheckoutService(
    OrakDbContext db,
    ShopCartReader carts,
    BuyerAddressService addresses,
    IClientIpHashProvider clientIp,
    ICacheInvalidationPublisher cache,
    TimeProvider clock)
{
    public const int AccessTokenLength = 32;

    /// <summary>How long an order keeps its stock without a payment.</summary>
    public static readonly TimeSpan ReservationTime = TimeSpan.FromMinutes(30);

    private const string CodePrefix = "SH";
    private const int MaxAttempts = 5;

    /// <returns>Null when the cart is empty or something in it cannot be bought; the cart page says what.</returns>
    public async Task<CheckoutQuote?> QuoteAsync(ShopCart cart, CancellationToken ct)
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
                m.Id, m.Name, m.Description, m.PriceRial / ShopProductValidator.RialPerToman, m.IsPaidToCarrier))
            .ToListAsync(ct);
        return new CheckoutQuote(lines, methods, Fingerprint(lines, methods));
    }

    /// <param name="checkoutId">Of the form. The same one never makes a second order.</param>
    /// <param name="cart">What to buy.</param>
    /// <param name="seenFingerprint">Of the <see cref="CheckoutQuote"/> the buyer saw.</param>
    /// <param name="input">The form.</param>
    /// <param name="buyer">Who is signed in; null for a guest.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<CheckoutOutcome> PlaceAsync(
        Guid checkoutId,
        ShopCart cart,
        string? seenFingerprint,
        CheckoutInput input,
        SignedInBuyer? buyer,
        CancellationToken ct)
    {
        if (await FindPlacedAsync(checkoutId, ct) is { } placed)
        {
            return placed;
        }

        if (!await carts.IsOrderingEnabledAsync(ct) || await QuoteAsync(cart, ct) is not { } quote)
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

        var isPriceChanged = quote.Fingerprint != seenFingerprint;
        if (isPriceChanged || shipping is null || errors.Count > 0)
        {
            return new CheckoutOutcome(IsPriceChanged: isPriceChanged, Errors: errors);
        }

        for (var attempt = 1; ; attempt++)
        {
            var order = Create(checkoutId, quote, recipient, shipping, buyer);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            try
            {
                if (!await StockReservation.TakeAsync(db, cache, order.Lines, ct))
                {
                    await transaction.RollbackAsync(ct);
                    return await FindPlacedAsync(checkoutId, ct) ?? new CheckoutOutcome(IsCartChanged: true);
                }

                db.Add(order);
                if (saved is not null)
                {
                    await addresses.UseAsync(buyer!, saved.Id, ct);
                }
                else if (buyer is not null && input.SaveAddress)
                {
                    await addresses.RememberAsync(buyer, recipient, ct);
                }

                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return new CheckoutOutcome(order.AccessToken);
            }
            catch (Exception e) when (DatabaseErrors.IsDeadlock(e))
            {
                // Nothing of it is stored, and the other side is through by now.
                db.ChangeTracker.Clear();
                if (attempt == MaxAttempts)
                {
                    throw;
                }
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                if (await FindPlacedAsync(checkoutId, ct) is { } same)
                {
                    return same;
                }

                // Another order has this code; draw a new one.
                if (attempt == MaxAttempts
                    || !await db.Set<Order>().AnyAsync(o => o.ReferenceCode == order.ReferenceCode, ct))
                {
                    throw;
                }
            }
        }
    }

    private Order Create(
        Guid checkoutId, CheckoutQuote quote, OrderRecipient recipient, CheckoutShipping shipping, SignedInBuyer? buyer)
    {
        const int rial = ShopProductValidator.RialPerToman;
        var now = clock.GetUtcNow();
        return Order.Place(
            checkoutId,
            ReferenceCode.Create(CodePrefix, TehranTime.DayOf(now)),
            RandomNumberGenerator.GetHexString(AccessTokenLength, lowercase: true),
            recipient,
            new ShippingMethodValues(
                shipping.Name, shipping.Description, shipping.PriceToman * rial, shipping.IsPaidToCarrier, IsActive: true),
            quote.Lines.Select((l, index) => OrderLine.Of(
                index + 1,
                l.ProductId,
                l.VariantId,
                l.ProductName,
                l.ColorName,
                l.SaleUnit,
                l.PriceToman * rial,
                l.Quantity,
                l.TotalToman * rial)),
            now + ReservationTime,
            clientIp.GetIpHash(),
            buyer?.Id);
    }

    private async Task<CheckoutOutcome?> FindPlacedAsync(Guid checkoutId, CancellationToken ct) =>
        await db.Set<Order>().Where(o => o.CheckoutId == checkoutId).Select(o => o.AccessToken).SingleOrDefaultAsync(ct)
            is { } token
            ? new CheckoutOutcome(token)
            : null;

    private static string Fingerprint(IEnumerable<ShopCartLine> lines, IEnumerable<CheckoutShipping> methods)
    {
        var parts = lines.Select(l => string.Create(CultureInfo.InvariantCulture, $"{l.VariantId:N}:{l.Quantity:0.##}:{l.PriceToman:0}"))
            .Concat(methods.Select(m => string.Create(CultureInfo.InvariantCulture, $"{m.Id:N}:{m.PriceToman:0}:{m.IsPaidToCarrier}")));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', parts))));
    }
}
