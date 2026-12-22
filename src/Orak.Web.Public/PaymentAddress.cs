namespace Orak.Web.Public;

internal static class PaymentAddress
{
    /// <summary>Where the gateway sends the buyer back to: the host the tenant was found by.</summary>
    public static Uri PaymentReturn(this HttpRequest request) =>
        new($"{request.Scheme}://{request.Host.ToUriComponent()}{ShopAddress.PaymentReturn}");
}
