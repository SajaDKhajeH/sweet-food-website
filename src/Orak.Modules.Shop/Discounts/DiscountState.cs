namespace Orak.Modules.Shop.Discounts;

/// <summary>In the order of the list.</summary>
public enum DiscountState
{
    Live,
    Scheduled,

    /// <summary>As many orders as the code was for have used it.</summary>
    UsedUp,

    Off,
    Ended,
}
