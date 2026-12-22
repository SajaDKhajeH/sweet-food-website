namespace Orak.Modules.Shop.Services;

public sealed record OrderPage(IReadOnlyList<OrderItem> Items, int TotalCount);
