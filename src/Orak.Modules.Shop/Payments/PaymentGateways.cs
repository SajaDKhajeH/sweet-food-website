namespace Orak.Modules.Shop.Payments;

/// <summary>The gateways of this server, at most one for each method. None at all on a server without payments.</summary>
public sealed class PaymentGateways(IReadOnlyList<IPaymentGateway> all)
{
    /// <summary>Whether shops can take payments at all on this server. The other methods come on top of the card.</summary>
    public bool IsEnabled => For(OnlinePaymentMethod.Card) is not null;

    public IReadOnlyList<IPaymentGateway> All => all;

    public IPaymentGateway? For(OnlinePaymentMethod method) => all.FirstOrDefault(g => g.Method == method);

    /// <param name="name">As stored with a payment.</param>
    public IPaymentGateway? Named(string name) => all.FirstOrDefault(g => g.Name == name);

    /// <param name="query">A value of the return address by its name.</param>
    /// <returns>The reference of a payment, for a gateway that sends it there.</returns>
    public string? ReadReference(Func<string, string?> query) =>
        all.Select(g => g.ReferenceParameter is { } name ? query(name) : null).FirstOrDefault(value => !string.IsNullOrEmpty(value));

    /// <param name="name">As stored with a payment that came through a gateway, also one that this server no longer has.</param>
    public static OnlinePaymentMethod MethodOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Contains(nameof(OnlinePaymentMethod.SnappPay), StringComparison.Ordinal) ? OnlinePaymentMethod.SnappPay
            : name.Contains(nameof(OnlinePaymentMethod.Digipay), StringComparison.Ordinal) ? OnlinePaymentMethod.Digipay
            : OnlinePaymentMethod.Card;
    }
}
