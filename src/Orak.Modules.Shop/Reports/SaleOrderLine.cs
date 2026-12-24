using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <param name="Id">Of the line.</param>
/// <param name="ProductId">What was ordered.</param>
/// <param name="VariantId">In which colour.</param>
/// <param name="ProductName">Its name then.</param>
/// <param name="ColorName">The name of the colour then.</param>
/// <param name="SaleUnit">The unit of the quantity.</param>
/// <param name="Quantity">How much.</param>
/// <param name="NetRial">What the buyer paid for it.</param>
internal sealed record SaleOrderLine(
    Guid Id,
    Guid ProductId,
    Guid VariantId,
    string ProductName,
    string? ColorName,
    string? SizeName,
    SaleUnit SaleUnit,
    decimal Quantity,
    decimal NetRial);
