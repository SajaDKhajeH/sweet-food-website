using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <summary>Goods that were sold or came back, one row of the file behind the sales report.</summary>
/// <param name="IsReturn">The quantity and the amount are negative then.</param>
/// <param name="AmountToman">Without the shipping.</param>
public sealed record SaleLine(
    DateTimeOffset At,
    string ReferenceCode,
    OrderSource Source,
    bool IsReturn,
    string ProductName,
    string? ColorName,
    string? SizeName,
    SaleUnit Unit,
    decimal Quantity,
    decimal AmountToman);
