namespace Orak.Modules.Shop.Services;

public sealed class ManualOrderLineInput
{
    public Guid VariantId { get; set; }

    public string? Quantity { get; set; }

    /// <summary>Other than that of the product; for the owner only.</summary>
    public string? PriceToman { get; set; }
}
