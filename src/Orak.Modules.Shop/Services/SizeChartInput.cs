using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>The form of a size chart, as typed.</summary>
public sealed class SizeChartInput
{
    public const int NameMaxLength = 100;
    public const int NoteMaxLength = CatalogFields.TextMaxLength;
    public const int MaxRows = 20;

    /// <summary>What <see cref="SizeChartService.GetAsync"/> gave, to notice a change by somebody else.</summary>
    public byte[]? Version { get; set; }

    public string? Name { get; set; }

    public SizeChartKind Kind { get; set; } = SizeChartKind.Body;

    public string? Note { get; set; }

    /// <summary>The columns.</summary>
    public List<BodyMeasure> Measures { get; set; } = [BodyMeasure.Bust, BodyMeasure.Waist, BodyMeasure.Hip];

    /// <summary>From the smallest size to the largest.</summary>
    public List<SizeChartRowInput> Rows { get; set; } = [new()];

    /// <summary>The name of a field of a row in the details of an error.</summary>
    /// <param name="row">Counted from 0.</param>
    /// <param name="measure">Null for the name of the size.</param>
    public static string FieldOf(int row, BodyMeasure? measure = null) => $"{nameof(Rows)}-{row}-{measure?.ToString() ?? nameof(SizeChartRowInput.Size)}";

    /// <summary>
    /// Usual measures of a woman's body in centimetres, close to the sizes of European patterns, to begin with; the shop
    /// checks them against what it sells (PRODUCT.md, A-26).
    /// </summary>
    public static List<SizeChartRowInput> Example() =>
    [
        Row("36", 84, 68, 92), Row("38", 88, 72, 96), Row("40", 92, 76, 100), Row("42", 96, 80, 104),
        Row("44", 100, 84, 108), Row("46", 104, 88, 112), Row("48", 110, 94, 118), Row("50", 116, 100, 124),
    ];

    private static SizeChartRowInput Row(string size, int bust, int waist, int hip) => new()
    {
        Size = size,
        Values = new()
        {
            [BodyMeasure.Bust] = PersianNumber.Format(bust),
            [BodyMeasure.Waist] = PersianNumber.Format(waist),
            [BodyMeasure.Hip] = PersianNumber.Format(hip),
        },
    };
}
