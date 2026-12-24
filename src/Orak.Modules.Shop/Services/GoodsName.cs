namespace Orak.Modules.Shop.Services;

/// <summary>What a line of an order is called.</summary>
/// <param name="Color">Null for a product without colours.</param>
/// <param name="Size">Null for what has no sizes; may be <see cref="SizeNames.MadeToMeasure"/>.</param>
public sealed record GoodsName(string Product, string? Color, string? Size);
