using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <summary>Money of an order that came in or went back, on its own day.</summary>
/// <param name="At">When.</param>
/// <param name="Order">Whose.</param>
/// <param name="IsReturn">Whether it went back; the amounts are positive either way.</param>
/// <param name="GoodsRial">For the goods.</param>
/// <param name="ShippingRial">For the shipping.</param>
/// <param name="Lines">The goods.</param>
internal sealed record SaleEntry(
    DateTimeOffset At,
    Order Order,
    bool IsReturn,
    decimal GoodsRial,
    decimal ShippingRial,
    IReadOnlyList<SaleEntryLine> Lines)
{
    /// <summary>For the goods, negative when it went back.</summary>
    public decimal NetGoodsRial => IsReturn ? -GoodsRial : GoodsRial;

    /// <summary>For the shipping, negative when it went back.</summary>
    public decimal NetShippingRial => IsReturn ? -ShippingRial : ShippingRial;

    /// <summary>The goods, negative when they went back.</summary>
    public IEnumerable<SaleEntryLine> NetLines =>
        IsReturn ? Lines.Select(l => l with { Quantity = -l.Quantity, AmountRial = -l.AmountRial }) : Lines;
}
