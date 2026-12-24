namespace Orak.Modules.Studio.Domain;

/// <summary>What the customer said, validated and normalized.</summary>
/// <param name="Mobile">Canonical.</param>
/// <param name="EventText">When, as the customer says it.</param>
internal sealed record StudioRequestValues(
    StudioRequestKind Kind,
    string FullName,
    string Mobile,
    Guid? OfferingId,
    string? OfferingTitle,
    string? EventText,
    string? City,
    string? Message);
