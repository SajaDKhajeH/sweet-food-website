using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A line of the order in the form of a return.</summary>
public sealed class OrderReturnLineInput
{
    public Guid LineId { get; init; }

    public string ProductName { get; init; } = string.Empty;

    public string? ColorName { get; init; }

    public string? SizeName { get; init; }

    public SaleUnit SaleUnit { get; init; }

    /// <summary>What the buyer paid for one unit, after every discount; not always whole.</summary>
    public decimal UnitPriceToman { get; init; }

    /// <summary>What did not come back yet.</summary>
    public decimal QuantityLeft { get; init; }

    /// <summary>What was not given back yet.</summary>
    public decimal AmountLeftToman { get; init; }

    /// <summary>Empty when it stays with the buyer.</summary>
    public string? Quantity { get; set; }

    public string? AmountToman { get; set; }

    public bool Restock { get; set; }
}
