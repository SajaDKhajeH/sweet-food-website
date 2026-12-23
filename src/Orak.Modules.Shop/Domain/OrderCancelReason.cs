namespace Orak.Modules.Shop.Domain;

/// <summary>Numeric values are stored in the database.</summary>
public enum OrderCancelReason
{
    OutOfStock = 1,
    BuyerRequest = 2,
    Payment = 3,
    Other = 4,
}
