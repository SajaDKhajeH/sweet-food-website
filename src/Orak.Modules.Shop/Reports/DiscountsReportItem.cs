using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <param name="Id">The discount.</param>
/// <param name="Name">For the owner.</param>
/// <param name="Kind">How it reaches the buyer.</param>
/// <param name="Code">Of a code.</param>
/// <param name="Orders">The orders that have it.</param>
/// <param name="SalesToman">What was paid for the goods it was for.</param>
/// <param name="GivenToman">What it took off, the shipping included.</param>
public sealed record DiscountsReportItem(
    Guid Id, string Name, DiscountKind Kind, string? Code, int Orders, decimal SalesToman, decimal GivenToman);
