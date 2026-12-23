using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Services;

/// <summary>The addresses a buyer has saved. Every query names the buyer: one of somebody else is not found.</summary>
public sealed class BuyerAddressService(OrakDbContext db, TimeProvider clock)
{
    public const int MaxCount = 10;

    /// <returns>The one used last comes first.</returns>
    public async Task<IReadOnlyList<SavedAddress>> ListAsync(SignedInBuyer buyer, CancellationToken ct) =>
        await Of(buyer)
            .OrderByDescending(a => a.LastUsedAt).ThenByDescending(a => a.Id)
            .Select(a => new SavedAddress(a.Id, a.FullName, a.Mobile, a.Province, a.City, a.Address, a.PostalCode))
            .ToListAsync(ct);

    public async Task<SavedAddress?> FindAsync(SignedInBuyer buyer, Guid id, CancellationToken ct) =>
        (await ListAsync(buyer, ct)).FirstOrDefault(a => a.Id == id);

    /// <summary>A new one that is there already is not kept twice: it is used from then on.</summary>
    /// <param name="buyer">Who saves it.</param>
    /// <param name="id">Null for a new one.</param>
    /// <param name="input">As typed.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<AddressOutcome> SaveAsync(SignedInBuyer buyer, Guid? id, RecipientInput input, CancellationToken ct)
    {
        var (recipient, errors) = CheckoutValidator.Validate(input);
        if (errors.Count > 0)
        {
            return new AddressOutcome(Errors: errors);
        }

        if (id is null)
        {
            if (await UseAsync(Same(buyer, recipient), ct) > 0)
            {
                return new AddressOutcome();
            }

            if (await Of(buyer).CountAsync(ct) >= MaxCount)
            {
                return new AddressOutcome(ShopErrors.TooManyAddresses);
            }

            db.Add(new BuyerAddress(buyer.Id, recipient, clock.GetUtcNow()));
        }
        else if (await Of(buyer).AsTracking().SingleOrDefaultAsync(a => a.Id == id, ct) is { } address)
        {
            address.Apply(recipient);
        }
        else
        {
            return new AddressOutcome(ShopErrors.AddressNotFound);
        }

        await db.SaveChangesAsync(ct);
        return new AddressOutcome();
    }

    /// <summary>Orders that went there keep it.</summary>
    /// <returns>Whether the buyer had it.</returns>
    public async Task<bool> DeleteAsync(SignedInBuyer buyer, Guid id, CancellationToken ct) =>
        await Of(buyer).Where(a => a.Id == id).ExecuteDeleteAsync(ct) > 0;

    /// <summary>The checkout offers it first from now on.</summary>
    /// <returns>Whether the buyer has it.</returns>
    public async Task<bool> UseAsync(SignedInBuyer buyer, Guid id, CancellationToken ct) =>
        await UseAsync(Of(buyer).Where(a => a.Id == id), ct) > 0;

    /// <summary>
    /// Adds the address of an order to the caller's unit of work, unless it is there already or there is no room for it.
    /// </summary>
    internal async Task RememberAsync(SignedInBuyer buyer, OrderRecipient recipient, CancellationToken ct)
    {
        if (await UseAsync(Same(buyer, recipient), ct) == 0 && await Of(buyer).CountAsync(ct) < MaxCount)
        {
            db.Add(new BuyerAddress(buyer.Id, recipient, clock.GetUtcNow()));
        }
    }

    private IQueryable<BuyerAddress> Same(SignedInBuyer buyer, OrderRecipient recipient) =>
        Of(buyer).Where(a => a.FullName == recipient.FullName
            && a.Mobile == recipient.Mobile
            && a.Province == recipient.Province
            && a.City == recipient.City
            && a.Address == recipient.Address
            && a.PostalCode == recipient.PostalCode);

    private Task<int> UseAsync(IQueryable<BuyerAddress> addresses, CancellationToken ct) =>
        addresses.ExecuteUpdateAsync(s => s.SetProperty(a => a.LastUsedAt, clock.GetUtcNow()), ct);

    private IQueryable<BuyerAddress> Of(SignedInBuyer buyer) => db.Set<BuyerAddress>().Where(a => a.BuyerId == buyer.Id);
}
