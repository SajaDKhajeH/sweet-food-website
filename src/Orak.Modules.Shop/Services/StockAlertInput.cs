namespace Orak.Modules.Shop.Services;

/// <summary>What a visitor fills in to hear when something is back.</summary>
public sealed class StockAlertInput
{
    /// <summary>The colour and size that is sold out.</summary>
    public Guid? VariantId { get; set; }

    public string? Mobile { get; set; }
}
