namespace Orak.Modules.Shop.Reports;

/// <summary>Money the shop still owes a buyer.</summary>
/// <param name="Since">When it became due.</param>
/// <param name="OrderId">Of the order.</param>
/// <param name="ReferenceCode">Of the order.</param>
/// <param name="FullName">Of the buyer; empty when nobody asked for it.</param>
/// <param name="AmountToman">What is left to give back.</param>
public sealed record RefundDue(DateTimeOffset Since, Guid OrderId, string ReferenceCode, string FullName, decimal AmountToman);
