namespace Orak.Modules.Shop.Discounts;

/// <summary>A discount that a few more goods would bring.</summary>
/// <param name="MissingToman">How much more.</param>
/// <param name="Percent">Null when it is an amount.</param>
/// <param name="AmountToman">What it takes off then.</param>
public sealed record CartOffer(decimal MissingToman, int? Percent, decimal AmountToman);
