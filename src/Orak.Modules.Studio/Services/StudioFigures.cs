using System.Text.Encodings.Web;
using System.Text.Json;

namespace Orak.Modules.Studio.Services;

internal static class StudioFigures
{
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Write(IEnumerable<StudioFigure> figures) => JsonSerializer.Serialize(figures, Options);

    public static IReadOnlyList<StudioFigure> Read(string? json) =>
        json is null ? [] : JsonSerializer.Deserialize<List<StudioFigure>>(json, Options) ?? [];
}
