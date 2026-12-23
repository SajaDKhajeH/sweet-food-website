namespace Orak.Modules.Shop.Domain;

/// <summary>How a buyer paid without our gateway. The name is stored as the gateway of the payment.</summary>
public enum ManualPaymentMethod
{
    CardToCard = 1,
    PosTerminal = 2,
    Cash = 3,
}
