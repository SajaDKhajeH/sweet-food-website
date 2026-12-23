namespace Orak.Modules.Shop.Discounts;

/// <summary>Why a code takes nothing off a cart.</summary>
public enum CodeProblem
{
    None,
    Unknown,

    /// <summary>It has not begun, or it is over.</summary>
    NotNow,

    /// <summary>As many orders as it was for have used it.</summary>
    UsedUp,

    NotForGoods,

    /// <summary>All goods it is for have a discount of their own.</summary>
    OnlyDiscounted,

    BelowMinimum,

    /// <summary>The discount of the cart takes off more, and only one of the two counts (R-02).</summary>
    CartIsBetter,

    /// <summary>
    /// Used by this buyer already, only for a first purchase, or for somebody else. Which of them is not said: it would
    /// tell whether a number has bought here (R-19).
    /// </summary>
    NotForBuyer,
}
