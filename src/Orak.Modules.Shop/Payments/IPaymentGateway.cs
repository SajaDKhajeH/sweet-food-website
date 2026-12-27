namespace Orak.Modules.Shop.Payments;

/// <summary>
/// The company that takes the money of the buyer for the tenant (ADR-0015, ADR-0028). A gateway that does not answer, or
/// not in time, is a result and not an exception.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>What a value of the return can have at most, see <see cref="ReadReturn"/>.</summary>
    const int MaxReturnDataLength = 200;

    /// <summary>What the buyer chooses to come here.</summary>
    OnlinePaymentMethod Method { get; }

    /// <summary>Stored with each payment.</summary>
    string Name { get; }

    /// <summary>
    /// The name in the query of the return address that carries the reference of the payment; null when the reference is the
    /// last part of its path.
    /// </summary>
    string? ReferenceParameter { get; }

    /// <summary>Whether <see cref="PaymentRequest.Purchase"/> is wanted.</summary>
    bool NeedsPurchase => false;

    /// <summary>Asks for a payment, once: another try could make a second one.</summary>
    /// <returns>Null when the gateway did not accept it or did not answer.</returns>
    Task<PaymentStart?> StartAsync(PaymentRequest request, CancellationToken ct);

    /// <summary>
    /// What the buyer brought back and <see cref="VerifyAsync"/> needs. Anybody can write it, so it proves nothing.
    /// </summary>
    /// <param name="reference">Of the payment.</param>
    /// <param name="field">A value of the return by its name; null when there is none.</param>
    /// <returns>Null when there is nothing to keep, as for a payment that was given up.</returns>
    string? ReadReturn(string reference, Func<string, string?> field) => null;

    /// <summary>Asks whether a payment was made, and makes it final where the gateway wants that. Can be repeated.</summary>
    Task<PaymentVerification> VerifyAsync(PaymentQuestion question, CancellationToken ct);

    /// <summary>Whether this gateway pays the shop only after it has heard that the goods arrived.</summary>
    /// <param name="returnData">Of a payment that was made.</param>
    bool WantsDeliveryReport(string? returnData) => false;

    /// <returns>False when the gateway did not accept it; it is told again later.</returns>
    Task<bool> ReportDeliveryAsync(DeliveryReport report, CancellationToken ct) => Task.FromResult(true);
}
