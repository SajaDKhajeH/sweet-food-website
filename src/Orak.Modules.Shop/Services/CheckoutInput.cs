namespace Orak.Modules.Shop.Services;

/// <summary>The form of the checkout, as typed.</summary>
public sealed class CheckoutInput
{
    public const int NameMaxLength = 100;
    public const int TextMaxLength = 500;
    public const int PostalCodeLength = 10;

    public string? FullName { get; set; }

    public string? Mobile { get; set; }

    public string? Province { get; set; }

    public string? City { get; set; }

    public string? Address { get; set; }

    public string? PostalCode { get; set; }

    public Guid? ShippingMethodId { get; set; }

    public string? Note { get; set; }

    public bool AcceptsTerms { get; set; }
}
