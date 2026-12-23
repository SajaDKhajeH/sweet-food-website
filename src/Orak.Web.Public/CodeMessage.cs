using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Discounts;
using Orak.SharedKernel.Text;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>What the buyer reads about a code (DISCOUNTS.md §4.4).</summary>
internal static class CodeMessage
{
    public static string For(IStringLocalizer<SharedResource> localizer, CodeProblem problem) => problem switch
    {
        CodeProblem.Unknown => localizer["Public.Code.Unknown"],
        CodeProblem.NotNow => localizer["Public.Code.NotNow"],
        CodeProblem.UsedUp => localizer["Public.Code.UsedUp"],
        CodeProblem.NotForGoods => localizer["Public.Code.NotForGoods"],
        CodeProblem.OnlyDiscounted => localizer["Public.Code.OnlyDiscounted"],
        CodeProblem.CartIsBetter => localizer["Public.Code.CartIsBetter"],
        CodeProblem.NotForBuyer => localizer["Public.Code.NotForBuyer"],
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, "A problem without a text."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, CartCode code) =>
        code.Problem == CodeProblem.BelowMinimum
            ? localizer["Public.Code.BelowMinimum", PersianNumber.Format(code.MinToman), PersianNumber.Format(code.MissingToman)]
            : For(localizer, code.Problem);
}
