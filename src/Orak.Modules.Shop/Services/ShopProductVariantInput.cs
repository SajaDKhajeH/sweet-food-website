using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>A colour in the product form, or one size of it.</summary>
public sealed class ShopProductVariantInput
{
    /// <summary>Null for a new variant.</summary>
    public Guid? Id { get; set; }

    /// <summary>May stay empty only for the single variant of a product without colours.</summary>
    public string? ColorName { get; set; }

    /// <summary>
    /// Null for what has no sizes; <see cref="SizeNames.MadeToMeasure"/> for sewing to measure. Counts only in a shop for
    /// clothing.
    /// </summary>
    public string? SizeName { get; set; }

    /// <summary>As "#rrggbb".</summary>
    public string? ColorHex { get; set; }

    public Guid? ImageMediaId { get; set; }

    public string? Stock { get; set; } = PersianNumber.Format(0);

    /// <summary>
    /// The stock the user saw. Only the difference to <see cref="Stock"/> is stored, so a sale made while the form was
    /// open is not overwritten.
    /// </summary>
    public decimal StockSeen { get; set; }

    public bool IsActive { get; set; } = true;
}
