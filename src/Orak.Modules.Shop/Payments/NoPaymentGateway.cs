namespace Orak.Modules.Shop.Payments;

/// <summary>For a server without a gateway.</summary>
internal sealed class NoPaymentGateway : IPaymentGateway
{
    public string Name => "None";

    public bool IsEnabled => false;

    public string ReferenceParameter => "reference";

    public Task<PaymentStart?> StartAsync(PaymentRequest request, CancellationToken ct) => Task.FromResult<PaymentStart?>(null);

    public Task<PaymentVerification> VerifyAsync(string credentials, string reference, decimal amountRial, CancellationToken ct) =>
        Task.FromResult(new PaymentVerification(PaymentOutcome.Unknown));
}
