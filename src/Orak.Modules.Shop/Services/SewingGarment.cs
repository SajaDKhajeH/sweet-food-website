using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A garment of an order that is sewn to measure, for the staff.</summary>
/// <param name="LineId">Of the order.</param>
/// <param name="ProductName">When it was ordered.</param>
/// <param name="ColorName">Null when the product has no colours.</param>
/// <param name="IsOpen">It is still with the shop, so that a stage can be recorded or taken back.</param>
/// <param name="Steps">The latest first.</param>
public sealed record SewingGarment(
    Guid LineId, string ProductName, string? ColorName, bool IsOpen, IReadOnlyList<SewingGarmentStep> Steps)
{
    /// <summary>Null while it waits.</summary>
    public SewingStage? Stage => Steps is [var latest, ..] ? latest.Stage : null;
}
