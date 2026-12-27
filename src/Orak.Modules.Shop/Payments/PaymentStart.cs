namespace Orak.Modules.Shop.Payments;

/// <param name="Reference">Of the payment, at the gateway and in its return address; at most <see cref="MaxReferenceLength"/> characters.</param>
/// <param name="PaymentPage">Where the buyer pays.</param>
/// <param name="Token">What else the gateway wants to hear when it is asked; at most <see cref="MaxTokenLength"/> characters.</param>
public sealed record PaymentStart(string Reference, Uri PaymentPage, string? Token = null)
{
    public const int MaxReferenceLength = 100;
    public const int MaxTokenLength = 500;
}
