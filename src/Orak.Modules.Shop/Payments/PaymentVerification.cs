namespace Orak.Modules.Shop.Payments;

/// <param name="Outcome">The answer of the gateway.</param>
/// <param name="BankReference">The number the bank gave a successful payment, for the tenant's accounts.</param>
public sealed record PaymentVerification(PaymentOutcome Outcome, string? BankReference = null)
{
    public const int MaxBankReferenceLength = 100;
}
