using Orak.Modules.Shop.Services;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>
/// The variants of a garment as a table: a row for each colour, a column for each size. The product form knows only a list
/// of colours in sizes, so this is read from it and written back before it is saved.
/// </summary>
public sealed class GarmentStock
{
    // Stands for the single column of a garment without sizes.
    private const string NoSize = "";

    private Dictionary<ShopProductVariantInput, int> _places = [];

    private GarmentStock()
    {
    }

    /// <summary>In the order of the site.</summary>
    public List<GarmentColor> Colors { get; } = [];

    /// <summary>
    /// The names of the columns, from the smallest; none for a garment without sizes. Sewing to measure is one of them.
    /// </summary>
    public IReadOnlyList<string> Sizes { get; private set; } = [];

    public bool IsMadeToMeasure => Sizes.Contains(SizeNames.MadeToMeasure);

    /// <returns>The sizes that a chart says nothing about. Sewing to measure needs no chart.</returns>
    public IReadOnlyList<string> MissingIn(SizeChartItem chart) =>
        [.. Sizes.Where(s => s != SizeNames.MadeToMeasure && !chart.Sizes.Contains(s))];

    /// <summary>What a cell can be found by, also where there are no sizes.</summary>
    public IReadOnlyList<string> Columns => Sizes.Count == 0 ? [NoSize] : Sizes;

    public static GarmentStock From(ShopProductInput input)
    {
        var stock = new GarmentStock();
        foreach (var color in input.Variants.GroupBy(v => v.ColorName))
        {
            var first = color.First();
            var row = new GarmentColor(new() { ColorName = first.ColorName, ColorHex = first.ColorHex, ImageMediaId = first.ImageMediaId });
            foreach (var variant in color)
            {
                row.Cells[variant.SizeName ?? NoSize] = variant;
            }

            stock.Colors.Add(row);
        }

        stock.Sizes = SizeNames.Sort(input.Variants.Select(v => v.SizeName).OfType<string>().Distinct());
        return stock;
    }

    /// <summary>
    /// What is empty is not offered. A colour that has nothing but empty cells is sent with one of them, so that the shop is
    /// told instead of losing it. Removed sizes stay in the cells, so that adding one again brings back its numbers.
    /// </summary>
    public void WriteTo(ShopProductInput input)
    {
        var variants = new List<ShopProductVariantInput>();
        foreach (var color in Colors)
        {
            var filled = Columns.Where(size => !string.IsNullOrWhiteSpace(color.CellOf(size).Stock)).ToList();
            foreach (var size in filled.Count == 0 && color.HasLook ? Columns.Take(1) : filled)
            {
                var cell = color.CellOf(size);

                (cell.ColorName, cell.ColorHex, cell.ImageMediaId) = (color.Look.ColorName, color.Look.ColorHex, color.Look.ImageMediaId);
                (cell.SizeName, cell.IsActive) = (size == NoSize ? null : size, true);
                variants.Add(cell);
            }
        }

        input.Variants = variants;
        _places = variants.Index().ToDictionary(v => v.Item, v => v.Index);
    }

    /// <returns>Where a cell was in the form that was last sent; null if it was not in it.</returns>
    public int? PlaceOf(ShopProductVariantInput cell) => _places.TryGetValue(cell, out var place) ? place : null;

    /// <returns>Those of a colour, in the form that was last sent.</returns>
    public IEnumerable<int> PlacesOf(GarmentColor color) => color.Cells.Values.Select(PlaceOf).OfType<int>().Order();

    /// <param name="names">As typed; those that are there already are left out.</param>
    public void AddSizes(IEnumerable<string> names) =>
        Sizes = SizeNames.Sort(Sizes.Concat(names.Select(SizeNames.Normalize).Where(n => n.Length > 0)).Distinct());

    public void RemoveSize(string name) => Sizes = [.. Sizes.Where(s => s != name)];
}
