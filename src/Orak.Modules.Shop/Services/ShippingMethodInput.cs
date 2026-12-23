namespace Orak.Modules.Shop.Services;

/// <summary>The form of a shipping method, as typed.</summary>
public sealed class ShippingMethodInput
{
    public const int NameMaxLength = CatalogFields.NameMaxLength;
    public const int TextMaxLength = CatalogFields.TextMaxLength;

    public string? Name { get; set; }

    /// <summary>For the buyer, such as how many days it takes.</summary>
    public string? Description { get; set; }

    /// <summary>For the whole order; zero is free. Not read when the buyer pays the carrier.</summary>
    public string? PriceToman { get; set; }

    /// <summary>Goods for this much are sent free; empty for no such offer. Not read when the buyer pays the carrier.</summary>
    public string? FreeFromToman { get; set; }

    public bool IsPaidToCarrier { get; set; }

    public bool IsActive { get; set; } = true;
}
