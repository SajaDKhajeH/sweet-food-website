using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>The form of the checkout, as typed.</summary>
public sealed class CheckoutInput : RecipientInput
{
    /// <summary>One of the saved addresses of a buyer who is signed in; the typed one does not count then.</summary>
    public Guid? AddressId { get; set; }

    /// <summary>Keeps the typed address for the next order of a buyer who is signed in.</summary>
    public bool SaveAddress { get; set; }

    public Guid? ShippingMethodId { get; set; }

    public string? Note { get; set; }

    /// <summary>In centimetres, for sewing to measure; by <see cref="MeasureKey"/>.</summary>
    public Dictionary<string, string?> Measures { get; set; } = [];

    public bool AcceptsTerms { get; set; }

    public static string MeasureKey(Guid variantId, BodyMeasure measure) => $"{variantId:N}-{(int)measure}";

    /// <summary>The name of the field in the errors of a <see cref="CheckoutOutcome"/>.</summary>
    public static string MeasureField(Guid variantId, BodyMeasure measure) => $"{nameof(Measures)}[{MeasureKey(variantId, measure)}]";
}
