using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Services;
using Orak.Web.Common;

namespace Orak.Web.Public;

internal static class BuyerOrderFilterNames
{
    public static string For(IStringLocalizer<SharedResource> localizer, BuyerOrderFilter filter) => filter switch
    {
        BuyerOrderFilter.All => localizer["Public.Account.Filter.All"],
        BuyerOrderFilter.Open => localizer["Public.Account.Filter.Open"],
        BuyerOrderFilter.Delivered => localizer["Public.Account.Filter.Delivered"],
        BuyerOrderFilter.Ended => localizer["Public.Account.Filter.Ended"],
        _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, "A filter without a name."),
    };
}
