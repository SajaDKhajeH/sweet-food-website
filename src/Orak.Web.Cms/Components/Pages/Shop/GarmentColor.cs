using Orak.Modules.Shop.Services;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>A row of <see cref="GarmentStock"/>.</summary>
/// <param name="look">Its name, sample and picture; the rest of it counts for nothing.</param>
public sealed class GarmentColor(ShopProductVariantInput look)
{
    public ShopProductVariantInput Look { get; } = look;

    /// <summary>Whether somebody has said anything about it.</summary>
    public bool HasLook => !string.IsNullOrWhiteSpace(Look.ColorName) || !string.IsNullOrWhiteSpace(Look.ColorHex) || Look.ImageMediaId is not null;

    /// <summary>By size, also those that are not shown now.</summary>
    public Dictionary<string, ShopProductVariantInput> Cells { get; } = [];

    /// <returns>An empty one for a size that was not there.</returns>
    public ShopProductVariantInput CellOf(string size)
    {
        if (!Cells.TryGetValue(size, out var cell))
        {
            Cells[size] = cell = new() { Stock = null };
        }

        return cell;
    }
}
