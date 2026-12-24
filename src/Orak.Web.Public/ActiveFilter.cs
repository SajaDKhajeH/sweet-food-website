using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Text;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>Something a list was asked for, with the list that no longer asks for it.</summary>
/// <param name="Text">What the visitor reads.</param>
/// <param name="Without">The address without it.</param>
internal sealed record ActiveFilter(string Text, string Without)
{
    public static IReadOnlyList<ActiveFilter> Of(ProductListModel list, IStringLocalizer<SharedResource> localizer)
    {
        var query = list.Query;
        var filters = new List<ActiveFilter>();
        if (query.Search is { } search)
        {
            Add(localizer["Public.Filter.Searched", search], query with { Search = null });
        }

        if (query.Category is { } slug)
        {
            Add(list.Categories.FirstOrDefault(c => c.Slug == slug)?.Name ?? slug, query with { Category = null });
        }

        foreach (var usage in query.Usages)
        {
            Add(usage, query with { Usages = Except(query.Usages, usage) });
        }

        foreach (var size in query.Sizes)
        {
            AddAsIs(GoodsNames.SizeInText(localizer, size), query with { Sizes = Except(query.Sizes, size) });
        }

        foreach (var color in query.Colors)
        {
            Add(ColorFamilyNames.Named(localizer, color), query with { Colors = Except(query.Colors, color) });
        }

        foreach (var material in query.Materials)
        {
            Add(material, query with { Materials = Except(query.Materials, material) });
        }

        if (query.MinPrice is not null || query.MaxPrice is not null)
        {
            var (min, max) = (query.MinPriceToman, query.MaxPriceToman);
            Add(
                (min, max) switch
                {
                    ({ } low, { } high) => localizer["Public.Filter.PriceBetween", PersianNumber.Format(low), PersianNumber.Format(high)],
                    ({ } low, null) => localizer["Public.Filter.PriceAbove", PersianNumber.Format(low)],
                    (null, { } high) => localizer["Public.Filter.PriceBelow", PersianNumber.Format(high)],
                    _ => localizer["Public.Filter.Price"],
                },
                query with { MinPrice = null, MaxPrice = null });
        }

        if (query.OnlyOnSale)
        {
            Add(localizer["Public.Filter.OnlyOnSale"], query with { OnlyOnSale = false });
        }

        if (query.OnlyAvailable)
        {
            Add(localizer["Public.Filter.OnlyAvailable"], query with { OnlyAvailable = false });
        }

        return filters;

        void Add(string text, ProductListQuery without) => AddAsIs(FaDigits.ToPersian(text), without);

        void AddAsIs(string text, ProductListQuery without) =>
            filters.Add(new ActiveFilter(text, ShopAddress.List(list.Path, without, 1)));

        static string[] Except(IReadOnlyList<string> all, string one) => [.. all.Where(x => x != one)];
    }
}
