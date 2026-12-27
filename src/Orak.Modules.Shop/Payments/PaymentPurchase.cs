namespace Orak.Modules.Shop.Payments;

/// <summary>What a company that lends to the buyer wants to know on top. A card gateway never gets it.</summary>
/// <param name="Attempt">Our name of this payment, new for each try: Latin letters in lower case and digits.</param>
/// <param name="Mobile">Of the buyer, 09…</param>
/// <param name="Items">Of the whole order, before <paramref name="DiscountRial"/>.</param>
/// <param name="DiscountRial">Of the whole order.</param>
/// <param name="ShippingRial">Zero when the carrier is paid.</param>
public sealed record PaymentPurchase(
    string Attempt, string Mobile, IReadOnlyList<PaymentItem> Items, decimal DiscountRial, decimal ShippingRial)
{
    public decimal GoodsRial => Items.Sum(i => i.Count * i.AmountRial);

    /// <summary>The number of the buyer stays out of logs.</summary>
    public override string ToString() => $"{nameof(PaymentPurchase)} {Attempt}";
}
