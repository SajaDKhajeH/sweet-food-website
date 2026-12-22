namespace Orak.Modules.Shop.Payments;

/// <param name="Reference">Of the payment at the gateway; at most <see cref="MaxReferenceLength"/> characters.</param>
/// <param name="PaymentPage">Where the buyer pays.</param>
public sealed record PaymentStart(string Reference, Uri PaymentPage)
{
    public const int MaxReferenceLength = 100;
}
