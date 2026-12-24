using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A garment that is paid and not sent yet, for those who sew it.</summary>
/// <param name="LineId">Of the order.</param>
/// <param name="OrderId">The order.</param>
/// <param name="ReferenceCode">Of the order.</param>
/// <param name="BuyerName">Who it is for.</param>
/// <param name="ProductName">When it was ordered.</param>
/// <param name="ColorName">Null when the product has no colours.</param>
/// <param name="Quantity">How many of the same.</param>
/// <param name="Measures">Of the buyer.</param>
/// <param name="Stage">Where it is; null while it waits.</param>
/// <param name="Since">Since when; the payment while it waits.</param>
/// <param name="RestToman">What the buyer still owes after a deposit, for the whole order.</param>
public sealed record SewingJob(
    Guid LineId,
    Guid OrderId,
    string ReferenceCode,
    string BuyerName,
    string ProductName,
    string? ColorName,
    decimal Quantity,
    MeasureValues Measures,
    SewingStage? Stage,
    DateTimeOffset Since,
    decimal RestToman);
