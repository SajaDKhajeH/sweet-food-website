using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

public sealed class ManualOrderLineInput
{
    public Guid VariantId { get; set; }

    public string? Quantity { get; set; }

    /// <summary>Of the buyer in centimetres, for sewing to measure.</summary>
    public Dictionary<BodyMeasure, string?> Measures { get; } = [];

    /// <summary>Other than that of the site; for the owner only. Empty for the price of the site, with its discounts.</summary>
    public string? PriceToman { get; set; }
}
