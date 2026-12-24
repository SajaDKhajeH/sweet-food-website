using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

internal sealed record SaleEntryLine(
    Guid ProductId, Guid VariantId, string ProductName, string? ColorName, string? SizeName, SaleUnit Unit, decimal Quantity, decimal AmountRial);
