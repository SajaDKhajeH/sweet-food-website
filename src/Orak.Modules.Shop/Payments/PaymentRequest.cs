namespace Orak.Modules.Shop.Payments;

/// <summary>What the gateway needs for one payment; nothing about the buyer.</summary>
/// <param name="Credentials">What the gateway knows the tenant by.</param>
/// <param name="AmountRial">In whole Rial; an adapter whose gateway counts in Toman converts it.</param>
/// <param name="OrderCode">For people.</param>
/// <param name="ReturnUrl">Where the buyer goes afterwards, paid or not.</param>
public sealed record PaymentRequest(string Credentials, decimal AmountRial, string OrderCode, Uri ReturnUrl)
{
    /// <summary>The credentials stay out of logs.</summary>
    public override string ToString() => $"{nameof(PaymentRequest)} {OrderCode}";
}
