using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>Where a buyer has orders sent to. An order keeps its own copy, so a change here alters none.</summary>
internal sealed class BuyerAddress : Entity, ITenantOwned
{
    private BuyerAddress()
    {
    }

    public BuyerAddress(Guid buyerId, OrderRecipient recipient, DateTimeOffset usedAt)
    {
        BuyerId = buyerId;
        LastUsedAt = usedAt;
        Apply(recipient);
    }

    public Guid TenantId { get; private set; }

    public Guid BuyerId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    /// <summary>Of the recipient, who may be somebody else than the buyer.</summary>
    public string Mobile { get; private set; } = string.Empty;

    public string Province { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    public string Address { get; private set; } = string.Empty;

    public string PostalCode { get; private set; } = string.Empty;

    /// <summary>The checkout offers the latest one first.</summary>
    public DateTimeOffset LastUsedAt { get; private set; }

    /// <summary>Without the note, which belongs to one order.</summary>
    public void Apply(OrderRecipient recipient)
    {
        FullName = recipient.FullName;
        Mobile = recipient.Mobile;
        Province = recipient.Province;
        City = recipient.City;
        Address = recipient.Address;
        PostalCode = recipient.PostalCode;
    }
}
