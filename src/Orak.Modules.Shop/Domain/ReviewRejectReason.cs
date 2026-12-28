namespace Orak.Modules.Shop.Domain;

/// <summary>Why a review is not published. That it is negative is none of them (PRODUCT-REVIEWS-PLAN.md §3).</summary>
public enum ReviewRejectReason
{
    Offensive = 1,
    PersonalData = 2,
    Advertising = 3,
    Unrelated = 4,
}
