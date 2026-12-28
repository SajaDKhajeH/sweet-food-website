using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Text;

namespace Orak.Web.Common;

/// <summary>What the parts of a review are called.</summary>
internal static class ReviewTexts
{
    /// <summary>A star alone says little, so each number has a word.</summary>
    public static string Rating(IStringLocalizer<SharedResource> localizer, int rating) => rating switch
    {
        1 => localizer["Shop.Review.Rating1"],
        2 => localizer["Shop.Review.Rating2"],
        3 => localizer["Shop.Review.Rating3"],
        4 => localizer["Shop.Review.Rating4"],
        5 => localizer["Shop.Review.Rating5"],
        _ => throw new ArgumentOutOfRangeException(nameof(rating), rating, "Not a number of stars."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, ReviewFit fit) => fit switch
    {
        ReviewFit.TooSmall => localizer["Shop.Review.TooSmall"],
        ReviewFit.RightSize => localizer["Shop.Review.RightSize"],
        ReviewFit.TooLarge => localizer["Shop.Review.TooLarge"],
        _ => throw new ArgumentOutOfRangeException(nameof(fit), fit, "A fit without a name."),
    };

    /// <summary>In a review: what the buyer says about the size.</summary>
    public static string Sentence(IStringLocalizer<SharedResource> localizer, ReviewFit fit) => fit switch
    {
        ReviewFit.TooSmall => localizer["Shop.Review.WasTooSmall"],
        ReviewFit.RightSize => localizer["Shop.Review.WasRightSize"],
        ReviewFit.TooLarge => localizer["Shop.Review.WasTooLarge"],
        _ => throw new ArgumentOutOfRangeException(nameof(fit), fit, "A fit without a name."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, ReviewStatus status) => status switch
    {
        ReviewStatus.Pending => localizer["Shop.Review.Pending"],
        ReviewStatus.Approved => localizer["Shop.Review.Approved"],
        ReviewStatus.Rejected => localizer["Shop.Review.Rejected"],
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "A status without a name."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, ReviewRejectReason reason) => reason switch
    {
        ReviewRejectReason.Offensive => localizer["Shop.Review.Offensive"],
        ReviewRejectReason.PersonalData => localizer["Shop.Review.PersonalData"],
        ReviewRejectReason.Advertising => localizer["Shop.Review.Advertising"],
        ReviewRejectReason.Unrelated => localizer["Shop.Review.Unrelated"],
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "A reason without a name."),
    };

    /// <summary>What stands beside a review.</summary>
    public static string Name(IStringLocalizer<SharedResource> localizer, string? name) =>
        name is null ? localizer["Shop.Review.Buyer"] : FaDigits.ToPersian(name);
}
