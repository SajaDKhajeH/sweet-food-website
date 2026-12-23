namespace Orak.Modules.Shop.Services;

/// <summary>A visit to the gateway that has not paid the order.</summary>
/// <param name="Reference">What the gateway calls it; its panel finds it by this.</param>
/// <param name="IsOpen">The gateway is still being asked.</param>
/// <param name="IsUnclear">The gateway never answered clearly, and nobody has looked it up yet.</param>
/// <param name="ReviewNote">What somebody found in the panel of the gateway.</param>
public sealed record OrderFileAttempt(
    Guid Id,
    string Gateway,
    string Reference,
    decimal AmountToman,
    DateTimeOffset StartedAt,
    bool IsOpen,
    bool IsUnclear,
    DateTimeOffset? ReviewedAt,
    string? ReviewNote);
