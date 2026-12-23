using System.IO.Compression;
using System.Xml.Linq;
using Orak.Web.Cms.Export;

namespace Orak.ComponentTests;

/// <summary>The Excel files. That Excel itself opens them was tried by hand.</summary>
[Trait("Feature", "F-SHP-31")]
public sealed class XlsxWriterTests
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    [Fact]
    public void Text_StaysTextAndNumbersAreNumbers()
    {
        var cells = Cells(["=1+1", "09121234567", "a\u0001b <&> \uD800", 1_850_000m, 2.5m, 3, null]);

        cells.Select(c => (string?)c.Attribute("t")).ShouldBe(["inlineStr", "inlineStr", "inlineStr", null, null, null, null]);
        cells.Take(3).Select(c => c.Value).ShouldBe(["=1+1", "09121234567", "ab <&> \uFFFD"]);
        cells.Skip(3).Select(c => c.Element(Main + "v")?.Value).ShouldBe(["1850000", "2.5", "3", null]);
        cells.ShouldAllBe(c => c.Element(Main + "f") == null);
    }

    [Fact]
    public void Sheets_ReadFromTheRightAndHaveAllowedNames()
    {
        var file = Open([new("a/b[c]:*?", ["x"], []), new(new string('n', 40), ["y"], [["1"]])]);

        Part(file, "xl/workbook.xml").Descendants(Main + "sheet").Select(s => (string)s.Attribute("name")!).ShouldBe(["abc", new string('n', 31)]);
        foreach (var number in new[] { 1, 2 })
        {
            ((string?)Part(file, $"xl/worksheets/sheet{number}.xml").Descendants(Main + "sheetView").Single().Attribute("rightToLeft")).ShouldBe("1");
        }

        // Every part is named, or Excel calls the file broken.
        var types = file.GetEntry("[Content_Types].xml").ShouldNotBeNull();
        using var reader = new StreamReader(types.Open());
        var text = reader.ReadToEnd();
        foreach (var part in file.Entries.Where(e => e.FullName.StartsWith("xl/", StringComparison.Ordinal) && !e.FullName.EndsWith(".rels", StringComparison.Ordinal)))
        {
            text.ShouldContain($"\"/{part.FullName}\"");
        }
    }

    private static List<XElement> Cells(IReadOnlyList<object?> row)
    {
        var file = Open([new("Sheet", [.. row.Select((_, i) => $"c{i}")], [row])]);
        return [.. Part(file, "xl/worksheets/sheet1.xml").Descendants(Main + "row").Last().Elements(Main + "c")];
    }

    private static ZipArchive Open(IReadOnlyList<Sheet> sheets) => new(new MemoryStream(XlsxWriter.Write(sheets)));

    private static XDocument Part(ZipArchive file, string name)
    {
        using var stream = file.GetEntry(name).ShouldNotBeNull().Open();
        return XDocument.Load(stream);
    }
}
