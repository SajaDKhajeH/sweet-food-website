using System.Text.Encodings.Web;
using System.Text.Json;

namespace Orak.Modules.Shop.Services;

/// <summary>A size in a chart.</summary>
/// <param name="Size">Its name.</param>
/// <param name="Measures">At least one.</param>
public sealed record SizeChartRow(string Size, MeasureValues Measures)
{
    // Goes to the database only, where Persian letters as escapes would not fit.
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static string ToJson(IEnumerable<SizeChartRow> rows) =>
        JsonSerializer.Serialize(rows.Select(r => new Stored(r.Size, r.Measures.ToString())), Options);

    internal static IReadOnlyList<SizeChartRow> ListFrom(string json) =>
        [.. (JsonSerializer.Deserialize<List<Stored>>(json) ?? []).Select(r => new SizeChartRow(r.Size, MeasureValues.Parse(r.Measures)))];

    private sealed record Stored(string Size, string Measures);
}
