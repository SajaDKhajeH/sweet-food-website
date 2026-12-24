using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <summary>What a buyer still owes after a deposit (ADR-0026).</summary>
/// <param name="Since">When the deposit was paid.</param>
/// <param name="OrderId">Whose.</param>
/// <param name="ReferenceCode">Of the order.</param>
/// <param name="FullName">Of the buyer.</param>
/// <param name="Status">Where the order is.</param>
/// <param name="AmountToman">What is left to pay.</param>
public sealed record RestDue(DateTimeOffset Since, Guid OrderId, string ReferenceCode, string FullName, OrderStatus Status, decimal AmountToman);
