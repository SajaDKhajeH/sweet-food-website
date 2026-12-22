namespace Orak.Modules.Shop.Services;

/// <summary>Why a quantity cannot be bought.</summary>
public enum SaleQuantityProblem
{
    None,

    /// <summary>Less than the smallest quantity, or between two steps.</summary>
    OffStep,

    /// <summary>More than there is.</summary>
    NotEnough,

    SoldOut,
}
