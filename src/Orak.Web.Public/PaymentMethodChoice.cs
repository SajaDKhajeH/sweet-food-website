using Orak.Modules.Shop.Payments;

namespace Orak.Web.Public;

/// <param name="Methods">What the shop offers.</param>
/// <param name="Chosen">Counts only when it is one of them.</param>
public sealed record PaymentMethodChoice(IReadOnlyList<OnlinePaymentMethod> Methods, OnlinePaymentMethod Chosen = OnlinePaymentMethod.Card)
{
    public const string FieldName = "PaymentMethod";
}
