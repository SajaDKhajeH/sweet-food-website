using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <summary>Money of an order that came in or went back, on its own day.</summary>
/// <param name="At">When.</param>
/// <param name="OrderId">Of the order.</param>
/// <param name="Source">Of the order.</param>
/// <param name="IsReturn">Whether it went back; the amounts are positive either way.</param>
/// <param name="GoodsRial">For the goods.</param>
/// <param name="ShippingRial">For the shipping.</param>
/// <param name="Lines">The goods.</param>
internal sealed record SaleEntry(
    DateTimeOffset At,
    Guid OrderId,
    OrderSource Source,
    bool IsReturn,
    decimal GoodsRial,
    decimal ShippingRial,
    IReadOnlyList<SaleEntryLine> Lines);
