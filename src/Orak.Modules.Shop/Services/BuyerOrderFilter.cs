namespace Orak.Modules.Shop.Services;

/// <summary>The parts of "my orders".</summary>
public enum BuyerOrderFilter
{
    All,

    /// <summary>Something is still to come: goods, a payment or money that goes back.</summary>
    Open,

    Delivered,

    /// <summary>Cancelled or expired.</summary>
    Ended,
}
