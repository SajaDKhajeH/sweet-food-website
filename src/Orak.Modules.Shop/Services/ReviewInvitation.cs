using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A product of an order that the buyer can write about, or has written about.</summary>
/// <param name="LineNumber">Of the line that leads to the form. A product in two colours is asked about once.</param>
/// <param name="VariantId">For the picture.</param>
/// <param name="ProductName">As it was bought.</param>
/// <param name="Status">Null until there is a review.</param>
/// <param name="Rating">1 to 5; 0 until there is a review.</param>
public sealed record ReviewInvitation(int LineNumber, Guid VariantId, string ProductName, ReviewStatus? Status, int Rating);
