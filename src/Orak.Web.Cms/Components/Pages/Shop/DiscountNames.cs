using Microsoft.Extensions.Localization;
using MudBlazor;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>What a discount is called and does, in the words of the owner.</summary>
internal static class DiscountNames
{
    /// <summary>In the order in which they are offered, with the word in the address of a new one.</summary>
    public static readonly IReadOnlyList<(DiscountKind Kind, string Word, string Icon)> Kinds =
    [
        (DiscountKind.ProductSale, "sale", Icons.Material.Outlined.LocalOffer),
        (DiscountKind.Code, "code", Icons.Material.Outlined.ConfirmationNumber),
        (DiscountKind.Quantity, "quantity", Icons.Material.Outlined.Straighten),
        (DiscountKind.Cart, "cart", Icons.Material.Outlined.ShoppingCart),
    ];

    public static string For(IStringLocalizer<SharedResource> localizer, DiscountKind kind) => kind switch
    {
        DiscountKind.ProductSale => localizer["Cms.Discount.Kind.ProductSale"],
        DiscountKind.Quantity => localizer["Cms.Discount.Kind.Quantity"],
        DiscountKind.Cart => localizer["Cms.Discount.Kind.Cart"],
        DiscountKind.Code => localizer["Cms.Discount.Kind.Code"],
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A kind without a name."),
    };

    /// <summary>What it is good for, with an example.</summary>
    public static string HelpFor(IStringLocalizer<SharedResource> localizer, DiscountKind kind, bool hasFabric) => kind switch
    {
        DiscountKind.ProductSale => hasFabric ? localizer["Cms.Discount.Help.ProductSale"] : localizer["Cms.Discount.Help.ProductSale.General"],
        DiscountKind.Quantity => hasFabric ? localizer["Cms.Discount.Help.Quantity"] : localizer["Cms.Discount.Help.Quantity.General"],
        DiscountKind.Cart => localizer["Cms.Discount.Help.Cart"],
        DiscountKind.Code => localizer["Cms.Discount.Help.Code"],
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A kind without a text."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, DiscountValueKind kind) => kind switch
    {
        DiscountValueKind.Percent => localizer["Cms.Discount.Value.Percent"],
        DiscountValueKind.Amount => localizer["Cms.Discount.Value.Amount"],
        DiscountValueKind.FreeShipping => localizer["Cms.Discount.Value.FreeShipping"],
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A value without a name."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, DiscountScope scope) => scope switch
    {
        DiscountScope.All => localizer["Cms.Discount.Scope.All"],
        DiscountScope.Categories => localizer["Cms.Discount.Scope.Categories"],
        DiscountScope.Products => localizer["Cms.Discount.Scope.Products"],
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "A scope without a name."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, DiscountState state) => state switch
    {
        DiscountState.Live => localizer["Cms.Discount.State.Live"],
        DiscountState.Scheduled => localizer["Cms.Discount.State.Scheduled"],
        DiscountState.UsedUp => localizer["Cms.Discount.State.UsedUp"],
        DiscountState.Off => localizer["Cms.Discount.State.Off"],
        DiscountState.Ended => localizer["Cms.Discount.State.Ended"],
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "A state without a name."),
    };

    public static StatusTone ToneOf(DiscountState state) => state switch
    {
        DiscountState.Live => StatusTone.Done,
        DiscountState.Scheduled => StatusTone.Waiting,
        _ => StatusTone.Off,
    };

    /// <summary>What it takes off, such as "20%, up to 200,000 Toman".</summary>
    public static string ValueOf(IStringLocalizer<SharedResource> localizer, DiscountItem item)
    {
        if (item.Kind == DiscountKind.Quantity)
        {
            var (from, percent) = item.Tiers[^1];
            return localizer["Cms.Discount.UpTo", Percent(percent), PersianNumber.Format(from), SaleUnitNames.For(localizer, item.SaleUnit!.Value)];
        }

        var value = item.ValueKind switch
        {
            DiscountValueKind.Percent => Percent(item.Value!.Value),
            DiscountValueKind.Amount => localizer["Shop.Price.Amount", PersianNumber.Format(item.Value!.Value)].Value,
            _ => For(localizer, item.ValueKind),
        };
        return item.MaxAmountToman is { } most ? localizer["Cms.Discount.AtMost", value, PersianNumber.Format(most)] : value;
    }

    /// <summary>For which goods, and from which sum on.</summary>
    public static string GoodsOf(IStringLocalizer<SharedResource> localizer, DiscountItem item)
    {
        const int shown = 2;
        var goods = item.Scope == DiscountScope.All ? For(localizer, item.Scope)
            : item.TargetNames.Count <= shown ? string.Join("\u060C ", item.TargetNames.Select(n => FaDigits.ToPersian(n)))
            : localizer["Cms.Discount.AndMore", FaDigits.ToPersian(item.TargetNames[0]), FaDigits.ToPersian(item.TargetNames.Count - 1)].Value;
        return item.MinGoodsToman is { } least ? localizer["Cms.Discount.FromSum", goods, PersianNumber.Format(least)] : goods;
    }

    public static string TimeOf(IStringLocalizer<SharedResource> localizer, IDateFormatter dates, DiscountItem item)
    {
        var start = item.State == DiscountState.Scheduled ? localizer["Cms.Discount.Since", dates.FormatDateTime(item.StartsAt!.Value)].Value : null;
        var end = item.EndsAt is { } at ? DiscountTexts.Until(localizer, dates, at) : null;
        return string.Join(' ', new[] { start, end }.OfType<string>().DefaultIfEmpty(localizer["Cms.Discount.NoEnd"]));
    }

    private static string Percent(decimal percent) => $"{PersianNumber.Format(percent)}\u066A";
}
