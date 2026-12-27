namespace Orak.Modules.Shop.Payments;

/// <summary>Tells a gateway that the goods of a payment arrived.</summary>
/// <param name="Credentials">What the gateway knows the tenant by.</param>
/// <param name="ReturnData">Of the payment.</param>
/// <param name="OrderCode">Serves as the number of the invoice.</param>
/// <param name="At">When they arrived.</param>
/// <param name="Products">Their ids, as in <see cref="PaymentItem"/>.</param>
public sealed record DeliveryReport(
    string Credentials, string ReturnData, string OrderCode, DateTimeOffset At, IReadOnlyList<string> Products)
{
    /// <summary>The credentials stay out of logs.</summary>
    public override string ToString() => $"{nameof(DeliveryReport)} {OrderCode}";
}
