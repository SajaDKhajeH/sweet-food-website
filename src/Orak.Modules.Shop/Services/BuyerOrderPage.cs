namespace Orak.Modules.Shop.Services;

public sealed record BuyerOrderPage(IReadOnlyList<BuyerOrderItem> Items, int Number, int PageCount);
