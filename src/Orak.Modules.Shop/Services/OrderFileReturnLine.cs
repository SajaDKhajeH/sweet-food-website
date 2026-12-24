using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

public sealed record OrderFileReturnLine(
    string ProductName, string? ColorName, string? SizeName, SaleUnit SaleUnit, decimal Quantity, decimal AmountToman, bool IsRestocked);
