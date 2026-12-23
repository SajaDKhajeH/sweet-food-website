using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>What somebody bought, with the names and prices of that moment.</summary>
internal sealed class Order : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    /// <summary>For people; unique within the tenant.</summary>
    public string ReferenceCode { get; private set; } = string.Empty;

    /// <summary>The secret in the buyer's link. In lower case, like every address of the site.</summary>
    public string AccessToken { get; private set; } = string.Empty;

    /// <summary>Who was signed in; null for a guest. Whoever proves to hold <see cref="Mobile"/> sees it either way.</summary>
    public Guid? BuyerId { get; private set; }

    /// <summary>The form it came from: sending that twice makes one order.</summary>
    public Guid CheckoutId { get; private set; }

    public OrderStatus Status { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string Mobile { get; private set; } = string.Empty;

    public string Province { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    public string Address { get; private set; } = string.Empty;

    public string PostalCode { get; private set; } = string.Empty;

    public string? BuyerNote { get; private set; }

    public string ShippingMethodName { get; private set; } = string.Empty;

    public decimal ShippingPriceRial { get; private set; }

    /// <summary>The buyer pays the carrier; the price is zero then.</summary>
    public bool IsShippingPaidToCarrier { get; private set; }

    public decimal ItemsTotalRial { get; private set; }

    public decimal TotalRial { get; private set; }

    public DateTimeOffset ReservedUntil { get; private set; }

    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>Of the parcel; null for a delivery that has none, such as by courier.</summary>
    public string? TrackingCode { get; private set; }

    public string? IpHash { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public ICollection<OrderLine> Lines { get; } = [];

    /// <summary>The one step the staff can take from here.</summary>
    public OrderStatus? NextStatus => Status switch
    {
        OrderStatus.Paid => OrderStatus.Preparing,
        OrderStatus.Preparing => OrderStatus.Shipped,
        OrderStatus.Shipped => OrderStatus.Delivered,
        _ => null,
    };

    public bool CanBeCancelled => Status is OrderStatus.PendingPayment or OrderStatus.Paid or OrderStatus.Preparing;

    /// <summary>A new order that waits for its payment.</summary>
    public static Order Place(
        Guid checkoutId,
        string referenceCode,
        string accessToken,
        OrderRecipient recipient,
        ShippingMethodValues shipping,
        IEnumerable<OrderLine> lines,
        DateTimeOffset reservedUntil,
        string? ipHash,
        Guid? buyerId)
    {
        var order = new Order
        {
            CheckoutId = checkoutId,
            ReferenceCode = referenceCode,
            AccessToken = accessToken,
            Status = OrderStatus.PendingPayment,
            FullName = recipient.FullName,
            Mobile = recipient.Mobile,
            Province = recipient.Province,
            City = recipient.City,
            Address = recipient.Address,
            PostalCode = recipient.PostalCode,
            BuyerNote = recipient.Note,
            ShippingMethodName = shipping.Name,
            ShippingPriceRial = shipping.PriceRial,
            IsShippingPaidToCarrier = shipping.IsPaidToCarrier,
            ReservedUntil = reservedUntil,
            IpHash = ipHash,
            BuyerId = buyerId,
        };
        foreach (var line in lines)
        {
            order.Lines.Add(line);
            order.ItemsTotalRial += line.LineTotalRial;
        }

        order.TotalRial = order.ItemsTotalRial + order.ShippingPriceRial;
        return order;
    }

    public bool TryAdvance(OrderStatus to, string? trackingCode)
    {
        if (NextStatus != to)
        {
            return false;
        }

        Status = to;
        TrackingCode ??= trackingCode;
        return true;
    }

    /// <summary>For one that was mistyped, or that the carrier gave later.</summary>
    public bool TryCorrectTrackingCode(string trackingCode)
    {
        if (Status != OrderStatus.Shipped || TrackingCode == trackingCode)
        {
            return false;
        }

        TrackingCode = trackingCode;
        return true;
    }

    public bool TryCancel()
    {
        if (!CanBeCancelled)
        {
            return false;
        }

        Status = OrderStatus.Cancelled;
        return true;
    }
}
