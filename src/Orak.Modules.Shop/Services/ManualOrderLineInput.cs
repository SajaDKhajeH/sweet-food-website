namespace Orak.Modules.Shop.Services;

public sealed class ManualOrderLineInput
{
    public Guid VariantId { get; set; }

    public string? Quantity { get; set; }

    /// <summary>Other than that of the site; for the owner only. Empty for the price of the site, with its discounts.</summary>
    public string? PriceToman { get; set; }
}
