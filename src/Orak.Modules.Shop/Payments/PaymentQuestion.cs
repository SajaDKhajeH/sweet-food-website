namespace Orak.Modules.Shop.Payments;

/// <summary>What is asked about a payment.</summary>
/// <param name="Credentials">What the gateway knows the tenant by.</param>
/// <param name="Reference">From <see cref="PaymentStart"/>.</param>
/// <param name="AmountRial">As stored with the payment; another amount is not a success.</param>
/// <param name="Token">From <see cref="PaymentStart"/>.</param>
/// <param name="ReturnData">From <see cref="IPaymentGateway.ReadReturn"/>; null while the buyer has not come back with one.</param>
public sealed record PaymentQuestion(
    string Credentials, string Reference, decimal AmountRial, string? Token = null, string? ReturnData = null)
{
    /// <summary>The credentials stay out of logs.</summary>
    public override string ToString() => $"{nameof(PaymentQuestion)} {Reference}";
}
