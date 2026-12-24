using System.Globalization;
using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>Some measures of a person or a garment, in centimetres; stored as a short text such as <c>1:168;2:92.5</c>.</summary>
public sealed class MeasureValues
{
    public const int MaxLength = 100;
    public const decimal Min = 10;
    public const decimal Max = 250;

    public static readonly MeasureValues None = new([]);

    private readonly SortedDictionary<BodyMeasure, decimal> _values;

    private MeasureValues(SortedDictionary<BodyMeasure, decimal> values) => _values = values;

    /// <summary>All there are, in the order they are asked and shown.</summary>
    public static IReadOnlyList<BodyMeasure> Known { get; } = [.. Enum.GetValues<BodyMeasure>().Where(m => m != BodyMeasure.None)];

    public IReadOnlyCollection<KeyValuePair<BodyMeasure, decimal>> Items => _values;

    public decimal? this[BodyMeasure measure] => _values.TryGetValue(measure, out var value) ? value : null;

    /// <summary>The single measures in a stored set of them.</summary>
    public static IReadOnlyList<BodyMeasure> In(BodyMeasure measures) => [.. Known.Where(m => measures.HasFlag(m))];

    public static MeasureValues Of(IEnumerable<KeyValuePair<BodyMeasure, decimal>> values) => new(new(values.ToDictionary()));

    /// <summary>Whatever cannot be read is left out.</summary>
    public static MeasureValues Parse(string? text)
    {
        var values = new SortedDictionary<BodyMeasure, decimal>();
        foreach (var part in (text ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Split(':') is [var key, var number]
                && int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var measure)
                && Known.Contains((BodyMeasure)measure)
                && decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            {
                values[(BodyMeasure)measure] = value;
            }
        }

        return new MeasureValues(values);
    }

    public override string ToString() => string.Join(
        ';', _values.Select(v => string.Create(CultureInfo.InvariantCulture, $"{(int)v.Key}:{v.Value:0.#}")));

    /// <summary>Reads what a buyer or the staff typed for sewing to measure.</summary>
    /// <param name="asked">Each of them is needed.</param>
    /// <param name="typed">Gives what was typed for a measure.</param>
    /// <param name="fail">Is told about each that is missing or cannot be right.</param>
    internal static MeasureValues Read(
        IReadOnlyList<BodyMeasure> asked, Func<BodyMeasure, string?> typed, Action<BodyMeasure, Error> fail)
    {
        var values = new SortedDictionary<BodyMeasure, decimal>();
        foreach (var measure in asked)
        {
            if (TryRead(typed(measure), out var value))
            {
                values[measure] = value;
            }
            else
            {
                fail(measure, ShopErrors.MeasureInvalid);
            }
        }

        return new MeasureValues(values);
    }

    /// <summary>With at most one decimal, the way a tape measure is read.</summary>
    internal static bool TryRead(string? text, out decimal value) =>
        SaleQuantity.TryParse(text, out value) && value is >= Min and <= Max && decimal.IsInteger(value * 10);
}
