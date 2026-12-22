namespace Orak.Modules.Shop.Payments;

/// <summary>
/// The company that takes the money of the buyer for the tenant (ADR-0015). A gateway that does not answer, or not in
/// time, is a result and not an exception.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>Stored with each payment.</summary>
    string Name { get; }

    /// <summary>Whether shops can take payments at all on this server.</summary>
    bool IsEnabled { get; }

    /// <summary>The name in the query of the return address that carries the reference of the payment.</summary>
    string ReferenceParameter { get; }

    /// <summary>Asks for a payment, once: another try could make a second one.</summary>
    /// <returns>Null when the gateway did not accept it or did not answer.</returns>
    Task<PaymentStart?> StartAsync(PaymentRequest request, CancellationToken ct);

    /// <summary>Asks whether a payment was made. Can be repeated.</summary>
    /// <param name="credentials">What the gateway knows the tenant by.</param>
    /// <param name="reference">From <see cref="PaymentStart"/>.</param>
    /// <param name="amountRial">As stored with the payment; another amount is not a success.</param>
    /// <param name="ct">Cancels the operation.</param>
    Task<PaymentVerification> VerifyAsync(string credentials, string reference, decimal amountRial, CancellationToken ct);
}
