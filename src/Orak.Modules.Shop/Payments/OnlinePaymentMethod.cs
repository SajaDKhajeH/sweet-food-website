namespace Orak.Modules.Shop.Payments;

/// <summary>What a buyer chooses to pay with on the site. Each one has a gateway of its own.</summary>
public enum OnlinePaymentMethod
{
    /// <summary>The whole amount with a bank card. Every shop that takes orders has it.</summary>
    Card = 1,

    /// <summary>In instalments, lent by SnappPay (ADR-0028).</summary>
    SnappPay = 2,

    /// <summary>In instalments, on credit or from the wallet of Digipay (ADR-0028).</summary>
    Digipay = 3,
}
