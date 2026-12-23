namespace Orak.Modules.Shop.Services;

/// <summary>The part of the work an order is in, as the staff goes through it.</summary>
public enum OrderQueue
{
    All = 0,

    /// <summary>Paid and not begun, or with money that has to be given back.</summary>
    NeedsAction = 1,

    Preparing = 2,
    Shipped = 3,
}
