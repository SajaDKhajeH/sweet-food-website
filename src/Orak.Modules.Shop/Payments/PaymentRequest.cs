namespace Orak.Modules.Shop.Payments;

/// <summary>What the gateway needs for one payment.</summary>
/// <param name="Credentials">What the gateway knows the tenant by.</param>
/// <param name="AmountRial">In whole Rial; an adapter whose gateway counts in Toman converts it.</param>
/// <param name="OrderCode">For people.</param>
/// <param name="ReturnUrl">Where the buyer goes afterwards, paid or not. An adapter may add its reference as the last part.</param>
/// <param name="Purchase">Only for <see cref="IPaymentGateway.NeedsPurchase"/>.</param>
public sealed record PaymentRequest(
    string Credentials, decimal AmountRial, string OrderCode, Uri ReturnUrl, PaymentPurchase? Purchase = null)
{
    /// <summary>The credentials stay out of logs.</summary>
    public override string ToString() => $"{nameof(PaymentRequest)} {OrderCode}";
}
