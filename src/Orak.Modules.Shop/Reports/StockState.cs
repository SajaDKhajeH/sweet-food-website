namespace Orak.Modules.Shop.Reports;

public enum StockState
{
    SoldOut = 1,

    /// <summary>There is some, but not more than the limit of the product or the shop.</summary>
    Low = 2,

    /// <summary>There is more than that.</summary>
    Available = 3,
}
