using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace Orak.Web.Cms.Export;

/// <summary>
/// Writes the few parts of an Excel file that a plain table needs (ECMA-376). Text is stored as text, so what a buyer
/// typed never runs as a formula, and a number that starts with a zero keeps it.
/// </summary>
internal static class XlsxWriter
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Package = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
    private const string SheetType = "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml";

    // The styles below, by their place in the list.
    private const string HeadStyle = "1";
    private const string NumberStyle = "2";
    private const string FractionStyle = "3";

    private const int MaxNameLength = 31;
    private const int MaxTextLength = 32_767;
    private const int MinWidth = 10;
    private const int MaxWidth = 50;

    public static byte[] Write(IReadOnlyList<Sheet> sheets)
    {
        using var file = new MemoryStream();
        using (var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            Part(archive, "[Content_Types].xml", xml => WriteContentTypes(xml, sheets.Count));
            Part(archive, "_rels/.rels", xml => WriteRelations(xml, [("rId1", "officeDocument", "xl/workbook.xml")]));
            Part(archive, "xl/workbook.xml", xml => WriteWorkbook(xml, sheets));
            Part(archive, "xl/_rels/workbook.xml.rels", xml => WriteRelations(
                xml,
                [
                    .. sheets.Select((_, i) => ($"rId{i + 1}", "worksheet", $"worksheets/sheet{i + 1}.xml")),
                    ($"rId{sheets.Count + 1}", "styles", "styles.xml"),
                ]));
            Part(archive, "xl/styles.xml", WriteStyles);
            for (var i = 0; i < sheets.Count; i++)
            {
                var sheet = sheets[i];
                Part(archive, $"xl/worksheets/sheet{i + 1}.xml", xml => WriteSheet(xml, sheet));
            }
        }

        return file.ToArray();
    }

    private static void Part(ZipArchive archive, string name, Action<XmlWriter> write)
    {
        using var stream = archive.CreateEntry(name, CompressionLevel.Fastest).Open();
        using var xml = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
        xml.WriteStartDocument(standalone: true);
        write(xml);
    }

    private static void WriteContentTypes(XmlWriter xml, int sheets)
    {
        xml.WriteStartElement("Types", ContentTypes);
        Default("rels", "application/vnd.openxmlformats-package.relationships+xml");
        Default("xml", "application/xml");
        Override("/xl/workbook.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml");
        Override("/xl/styles.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml");
        for (var i = 1; i <= sheets; i++)
        {
            Override($"/xl/worksheets/sheet{i}.xml", SheetType);
        }

        xml.WriteEndElement();

        void Default(string extension, string type) => Element(xml, "Default", ("Extension", extension), ("ContentType", type));

        void Override(string part, string type) => Element(xml, "Override", ("PartName", part), ("ContentType", type));
    }

    private static void WriteRelations(XmlWriter xml, IEnumerable<(string Id, string Type, string Target)> relations)
    {
        xml.WriteStartElement("Relationships", Package);
        foreach (var (id, type, target) in relations)
        {
            Element(xml, "Relationship", ("Id", id), ("Type", $"{Relations}/{type}"), ("Target", target));
        }

        xml.WriteEndElement();
    }

    private static void WriteWorkbook(XmlWriter xml, IReadOnlyList<Sheet> sheets)
    {
        xml.WriteStartElement("workbook", Main);
        xml.WriteAttributeString("xmlns", "r", null, Relations);
        xml.WriteStartElement("sheets");
        for (var i = 0; i < sheets.Count; i++)
        {
            xml.WriteStartElement("sheet");
            xml.WriteAttributeString("name", NameOf(sheets[i].Name));
            xml.WriteAttributeString("sheetId", Text(i + 1));
            xml.WriteAttributeString("id", Relations, $"rId{i + 1}");
            xml.WriteEndElement();
        }

        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void WriteStyles(XmlWriter xml)
    {
        xml.WriteStartElement("styleSheet", Main);
        xml.WriteStartElement("fonts");
        xml.WriteStartElement("font");
        Element(xml, "sz", ("val", "11"));
        Element(xml, "name", ("val", "Tahoma"));
        xml.WriteEndElement();
        xml.WriteStartElement("font");
        Element(xml, "b");
        Element(xml, "sz", ("val", "11"));
        Element(xml, "name", ("val", "Tahoma"));
        xml.WriteEndElement();
        xml.WriteEndElement();

        // Excel expects these two fills in every file.
        xml.WriteStartElement("fills");
        foreach (var pattern in new[] { "none", "gray125" })
        {
            xml.WriteStartElement("fill");
            Element(xml, "patternFill", ("patternType", pattern));
            xml.WriteEndElement();
        }

        xml.WriteEndElement();
        xml.WriteStartElement("borders");
        Element(xml, "border");
        xml.WriteEndElement();
        xml.WriteStartElement("cellStyleXfs");
        Element(xml, "xf");
        xml.WriteEndElement();
        xml.WriteStartElement("cellXfs");
        Element(xml, "xf");
        Element(xml, "xf", ("fontId", "1"), ("applyFont", "1"));

        // Built in: #,##0 and #,##0.00.
        Element(xml, "xf", ("numFmtId", "3"), ("applyNumberFormat", "1"));
        Element(xml, "xf", ("numFmtId", "4"), ("applyNumberFormat", "1"));
        xml.WriteEndElement();
        xml.WriteStartElement("cellStyles");
        Element(xml, "cellStyle", ("name", "Normal"), ("xfId", "0"), ("builtinId", "0"));
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void WriteSheet(XmlWriter xml, Sheet sheet)
    {
        xml.WriteStartElement("worksheet", Main);
        xml.WriteStartElement("sheetViews");
        xml.WriteStartElement("sheetView");
        xml.WriteAttributeString("rightToLeft", "1");
        xml.WriteAttributeString("workbookViewId", "0");

        // The names of the columns stay in sight.
        Element(xml, "pane", ("ySplit", "1"), ("topLeftCell", "A2"), ("activePane", "bottomLeft"), ("state", "frozen"));
        xml.WriteEndElement();
        xml.WriteEndElement();

        xml.WriteStartElement("cols");
        for (var i = 0; i < sheet.Columns.Count; i++)
        {
            Element(xml, "col", ("min", Text(i + 1)), ("max", Text(i + 1)), ("width", Text(WidthOf(sheet, i))), ("customWidth", "1"));
        }

        xml.WriteEndElement();
        xml.WriteStartElement("sheetData");
        WriteRow(xml, sheet.Columns, isHead: true);
        foreach (var row in sheet.Rows)
        {
            WriteRow(xml, row, isHead: false);
        }

        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void WriteRow(XmlWriter xml, IReadOnlyList<object?> cells, bool isHead)
    {
        xml.WriteStartElement("row");
        foreach (var cell in cells)
        {
            xml.WriteStartElement("c");
            switch (cell)
            {
                case null:
                    break;
                case int or decimal:
                    var number = Convert.ToDecimal(cell, CultureInfo.InvariantCulture);
                    xml.WriteAttributeString("s", decimal.IsInteger(number) ? NumberStyle : FractionStyle);
                    xml.WriteElementString("v", Text(number));
                    break;
                default:
                    if (isHead)
                    {
                        xml.WriteAttributeString("s", HeadStyle);
                    }

                    xml.WriteAttributeString("t", "inlineStr");
                    xml.WriteStartElement("is");
                    xml.WriteStartElement("t");
                    xml.WriteAttributeString("xml", "space", null, "preserve");
                    xml.WriteString(Clean(cell.ToString()!));
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                    break;
            }

            xml.WriteEndElement();
        }

        xml.WriteEndElement();
    }

    private static void Element(XmlWriter xml, string name, params ReadOnlySpan<(string Name, string Value)> attributes)
    {
        xml.WriteStartElement(name);
        foreach (var (attribute, value) in attributes)
        {
            xml.WriteAttributeString(attribute, value);
        }

        xml.WriteEndElement();
    }

    private static string Text(IFormattable value) => value.ToString(null, CultureInfo.InvariantCulture);

    /// <summary>By the first rows; reading all of a long sheet twice is not worth it.</summary>
    private static int WidthOf(Sheet sheet, int column) =>
        Math.Clamp(sheet.Rows.Take(100).Select(r => r[column]?.ToString()?.Length ?? 0).Append(sheet.Columns[column].Length).Max() + 3, MinWidth, MaxWidth);

    /// <summary>Without the characters Excel does not allow in the name of a sheet.</summary>
    private static string NameOf(string name)
    {
        var allowed = string.Concat(name.Where(c => !@"[]:*?/\".Contains(c, StringComparison.Ordinal)));
        return allowed.Length <= MaxNameLength ? allowed : allowed[..MaxNameLength];
    }

    /// <summary>Without what cannot stand in XML, which would make the whole file unreadable.</summary>
    private static string Clean(string text)
    {
        var clean = text.All(XmlConvert.IsXmlChar) ? text : string.Concat(text.EnumerateRunes().Where(IsAllowed));
        return clean.Length <= MaxTextLength ? clean : clean[..MaxTextLength];

        // A half of a pair became the replacement character.
        static bool IsAllowed(Rune rune) => !rune.IsBmp || XmlConvert.IsXmlChar((char)rune.Value);
    }
}
