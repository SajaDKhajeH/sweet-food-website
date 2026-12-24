using System.Linq.Expressions;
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

    public OrderSource Source { get; private set; }

    public OrderStatus Status { get; private set; }

    /// <summary>Only of one that was cancelled.</summary>
    public OrderCancelReason? CancelReason { get; private set; }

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

    /// <summary>The lines together, before <see cref="DiscountRial"/>.</summary>
    public decimal ItemsTotalRial { get; private set; }

    /// <summary>Off the goods of the whole order: by the code, or else by the discount of the cart (ADR-0021).</summary>
    public decimal DiscountRial { get; private set; }

    /// <summary>What the code took off the shipping; <see cref="ShippingPriceRial"/> is without it.</summary>
    public decimal ShippingDiscountRial { get; private set; }

    /// <summary>The <see cref="DiscountKind.Code"/> discount that was used; null when it took nothing off.</summary>
    public Guid? CodeDiscountId { get; private set; }

    /// <summary>As the buyer typed it.</summary>
    public string? DiscountCode { get; private set; }

    /// <summary>The <see cref="DiscountKind.Cart"/> discount; <see cref="DiscountRial"/> is its amount then.</summary>
    public Guid? CartDiscountId { get; private set; }

    /// <summary>Of <see cref="CartDiscountId"/>, as the buyer saw it.</summary>
    public string? CartDiscountName { get; private set; }

    public decimal TotalRial { get; private set; }

    /// <summary>
    /// What is paid after the first payment (ADR-0026): zero without a deposit, and again as soon as it is paid. Less goes
    /// back to the buyer first out of this, and only then as money.
    /// </summary>
    public decimal RestRial { get; private set; }

    /// <summary>What the shop kept of the money of an order that was cancelled; the rest went back.</summary>
    public decimal KeptRial { get; private set; }

    public DateTimeOffset ReservedUntil { get; private set; }

    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>Of the parcel; null for a delivery that has none, such as by courier.</summary>
    public string? TrackingCode { get; private set; }

    public string? IpHash { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public ICollection<OrderLine> Lines { get; } = [];

    /// <summary>Paid in part, and the other part is owed now: <see cref="OwesRest"/> for a query.</summary>
    public static readonly Expression<Func<Order, bool>> IsRestDue = o => o.RestRial > 0
        && (o.Status == OrderStatus.Paid || o.Status == OrderStatus.Preparing || o.Status == OrderStatus.Shipped || o.Status == OrderStatus.Delivered);

    /// <summary>The one step the staff can take from here.</summary>
    public OrderStatus? NextStatus => Status switch
    {
        OrderStatus.Paid => OrderStatus.Preparing,
        OrderStatus.Preparing => OrderStatus.Shipped,
        OrderStatus.Shipped => OrderStatus.Delivered,
        _ => null,
    };

    public bool CanBeCancelled => Status is OrderStatus.PendingPayment or OrderStatus.Paid or OrderStatus.Preparing;

    public bool CanChangeRecipient => CanBeCancelled;

    /// <summary>The buyer paid, and the order was not cancelled.</summary>
    public bool CanBeReturned => Status is OrderStatus.Paid or OrderStatus.Preparing or OrderStatus.Shipped or OrderStatus.Delivered;

    /// <summary>What makes it a paid order: everything, or the deposit.</summary>
    public decimal FirstPaymentRial => TotalRial - RestRial;

    /// <summary>It was paid in part, and the other part is owed now.</summary>
    public bool OwesRest => RestRial > 0 && CanBeReturned;

    /// <summary>An order of the site is paid by the gateway only (ADR-0020).</summary>
    public bool CanBePaidByHand =>
        Source != OrderSource.Site && Status is (OrderStatus.PendingPayment or OrderStatus.Expired);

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
        Guid? buyerId,
        OrderSource source = OrderSource.Site,
        OrderDiscounts? discounts = null,
        decimal restRial = 0)
    {
        var order = new Order
        {
            CheckoutId = checkoutId,
            Source = source,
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
            ShippingDiscountRial = discounts?.ShippingRial ?? 0,
            CodeDiscountId = discounts?.CodeId,
            DiscountCode = discounts?.Code,
            CartDiscountId = discounts?.CartId,
            CartDiscountName = discounts?.CartName,
            RestRial = restRial,
        };
        foreach (var line in lines)
        {
            order.Lines.Add(line);
            order.ItemsTotalRial += line.LineTotalRial;
            order.DiscountRial += line.OrderDiscountRial;
        }

        order.TotalRial = order.ItemsTotalRial - order.DiscountRial + order.ShippingPriceRial;
        return order;
    }

    /// <summary>For one of the staff whose money is there when it is written down. Over the counter the goods are gone, too.</summary>
    public void PayAtOnce(DateTimeOffset now)
    {
        Status = Source == OrderSource.InStore ? OrderStatus.Delivered : OrderStatus.Paid;
        PaidAt = now;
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

    /// <summary>For a mistake in the address. Possible until the parcel is on its way.</summary>
    public bool TryChangeRecipient(OrderRecipient recipient)
    {
        if (!CanChangeRecipient)
        {
            return false;
        }

        FullName = recipient.FullName;
        Mobile = recipient.Mobile;
        Province = recipient.Province;
        City = recipient.City;
        Address = recipient.Address;
        PostalCode = recipient.PostalCode;
        return true;
    }

    /// <param name="reason">Counted in the reports.</param>
    /// <param name="keptRial">Of the money that arrived, what does not go back.</param>
    public bool TryCancel(OrderCancelReason reason, decimal keptRial = 0)
    {
        if (!CanBeCancelled)
        {
            return false;
        }

        Status = OrderStatus.Cancelled;
        CancelReason = reason;
        KeptRial = keptRial;
        return true;
    }
}
