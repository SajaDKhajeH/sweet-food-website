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

    public bool AcceptsTerms { get; set; }
}
