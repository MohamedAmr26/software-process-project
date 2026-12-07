using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Services.Helpers;

internal static class XlsxWorkbook
{
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace StrictSpreadsheet = "http://purl.oclc.org/ooxml/spreadsheetml/main";
    private static readonly XNamespace ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace OfficeRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace StrictOfficeRelationships = "http://purl.oclc.org/ooxml/officeDocument/relationships";
    private static readonly Uri PackageRoot = new("https://workbook.invalid/");
    private static readonly Regex EncodedCharacters = new(@"_x([0-9a-fA-F]{4})_", RegexOptions.CultureInvariant);
    private static readonly Regex CharactersToEncode = new(
        @"_x[0-9a-fA-F]{4}_|[\u0000-\u0008\u000B-\u000D\u000E-\u001F\uFFFE\uFFFF]", RegexOptions.CultureInvariant);

    internal static IReadOnlyList<string>? ReadFirstColumn(Stream stream, string sheetName)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        if (ReadPart(archive, "[Content_Types].xml").Name != ContentTypes + "Types")
        {
            throw new InvalidDataException();
        }

        var rootRelationships = ReadRelationships(archive, "");
        var workbookPath = ResolvePart("", FindRelationship(rootRelationships, "officeDocument"));
        var workbook = ReadPart(archive, workbookPath);
        var spreadsheet = workbook.Name.Namespace;
        if ((spreadsheet != Spreadsheet && spreadsheet != StrictSpreadsheet) || workbook.Name != spreadsheet + "workbook")
        {
            throw new InvalidDataException();
        }

        var sheets = workbook.Element(spreadsheet + "sheets") ?? throw new InvalidDataException();
        var sheet = sheets.Elements(spreadsheet + "sheet").FirstOrDefault(element =>
            string.Equals((string?)element.Attribute("name"), sheetName, StringComparison.OrdinalIgnoreCase));
        if (sheet is null)
        {
            return null;
        }

        var sheetId = (string?)sheet.Attribute(OfficeRelationships + "id") ??
            (string?)sheet.Attribute(StrictOfficeRelationships + "id") ?? throw new InvalidDataException();
        var relationships = ReadRelationships(archive, workbookPath);
        var worksheet = ReadPart(archive, ResolvePart(workbookPath, FindRelationship(relationships, "worksheet", sheetId)));
        if (worksheet.Name != spreadsheet + "worksheet")
        {
            throw new InvalidDataException();
        }

        var sheetData = worksheet.Element(spreadsheet + "sheetData") ?? throw new InvalidDataException();
        var sharedStringsRelationship = FindRelationship(relationships, "sharedStrings");
        var sharedStrings = sharedStringsRelationship is null
            ? Array.Empty<string>()
            : ReadPart(archive, ResolvePart(workbookPath, sharedStringsRelationship))
                .Elements(spreadsheet + "si").Select(item => ReadText(item, spreadsheet)).ToArray();

        var values = new List<string>();
        int rowNumber = 0;
        foreach (var row in sheetData.Elements(spreadsheet + "row"))
        {
            rowNumber = (int?)row.Attribute("r") ?? rowNumber + 1;
            if (rowNumber < 2)
            {
                continue;
            }

            var cell = row.Elements(spreadsheet + "c").FirstOrDefault();
            var reference = (string?)cell?.Attribute("r");
            if (cell is null || (reference is not null &&
                (reference.Length < 2 || reference[0] != 'A' || !char.IsAsciiDigit(reference[1]))))
            {
                continue;
            }

            var value = ReadCell(cell, spreadsheet, sharedStrings).Trim();
            if (value.Length > 0)
            {
                values.Add(value);
            }
        }

        return values;
    }

    private static string ReadCell(XElement cell, XNamespace spreadsheet, string[] sharedStrings)
    {
        var value = (string?)cell.Element(spreadsheet + "v") ?? "";
        switch ((string?)cell.Attribute("t"))
        {
            case "inlineStr":
                return ReadText(cell.Element(spreadsheet + "is"), spreadsheet);
            case "s":
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ||
                    (uint)index >= (uint)sharedStrings.Length)
                {
                    throw new InvalidDataException();
                }

                return sharedStrings[index];
            case "b":
                return value switch
                {
                    "1" => bool.TrueString,
                    "0" => bool.FalseString,
                    _ => ""
                };
            case "e":
                return "";
            default:
                return DecodeText(value);
        }
    }

    private static string ReadText(XElement? item, XNamespace spreadsheet)
    {
        return item is null
            ? ""
            : DecodeText(string.Concat(item.Elements()
                .Select(element => element.Name == spreadsheet + "r" ? element.Element(spreadsheet + "t") : element)
                .Where(element => element?.Name == spreadsheet + "t")
                .Select(element => element!.Value)));
    }

    private static string DecodeText(string value)
    {
        return EncodedCharacters.Replace(value, match =>
            ((char)int.Parse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());
    }

    private static IEnumerable<XElement> ReadRelationships(ZipArchive archive, string part)
    {
        int slash = part.LastIndexOf('/') + 1;
        var root = ReadPart(archive, $"{part[..slash]}_rels/{part[slash..]}.rels");
        return root.Elements(PackageRelationships + "Relationship");
    }

    private static XElement? FindRelationship(IEnumerable<XElement> relationships, string type, string? id = null)
    {
        return relationships.FirstOrDefault(relationship =>
            (id is null || (string?)relationship.Attribute("Id") == id) &&
            ((string?)relationship.Attribute("Type") == OfficeRelationships.NamespaceName + "/" + type ||
             (string?)relationship.Attribute("Type") == StrictOfficeRelationships.NamespaceName + "/" + type));
    }

    private static string ResolvePart(string parent, XElement? relationship)
    {
        var target = (string?)relationship?.Attribute("Target");
        if (string.IsNullOrEmpty(target) || (string?)relationship?.Attribute("TargetMode") == "External" ||
            !Uri.TryCreate(new Uri(PackageRoot, parent), target, out var part) ||
            part.Scheme != PackageRoot.Scheme || part.Authority != PackageRoot.Authority ||
            part.Query.Length > 0 || part.Fragment.Length > 0)
        {
            throw new InvalidDataException();
        }

        return part.AbsolutePath[1..];
    }

    private static XElement ReadPart(ZipArchive archive, string part)
    {
        var entry = archive.GetEntry(part) ?? throw new InvalidDataException();
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 32 * 1024 * 1024
        });
        return XDocument.Load(reader).Root ?? throw new InvalidDataException();
    }

    internal static MemoryStream WriteSheet(string sheetName, string[] headers, IEnumerable<object?[]> rows)
    {
        var memory = new MemoryStream();
        using (var workbook = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            WritePart(workbook, "[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """);
            WritePart(workbook, "_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            WritePart(workbook, "xl/_rels/workbook.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                  <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
                </Relationships>
                """);
            var sheet = new XElement(Spreadsheet + "sheet",
                new XAttribute("name", sheetName), new XAttribute("sheetId", 1), new XAttribute(OfficeRelationships + "id", "rId1"));
            var workbookPart = new XElement(Spreadsheet + "workbook", new XAttribute(XNamespace.Xmlns + "r", OfficeRelationships),
                new XElement(Spreadsheet + "sheets", sheet));
            WritePart(workbook, "xl/workbook.xml", workbookPart.ToString(SaveOptions.DisableFormatting));
            WritePart(workbook, "xl/styles.xml", """
                <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                  <fonts count="2">
                    <font><sz val="11"/><name val="Calibri"/></font>
                    <font><b/><sz val="11"/><name val="Calibri"/></font>
                  </fonts>
                  <fills count="3">
                    <fill><patternFill patternType="none"/></fill>
                    <fill><patternFill patternType="gray125"/></fill>
                    <fill><patternFill patternType="solid"><fgColor rgb="FFD3D3D3"/><bgColor indexed="64"/></patternFill></fill>
                  </fills>
                  <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
                  <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
                  <cellXfs count="2">
                    <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
                    <xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1"/>
                  </cellXfs>
                  <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
                </styleSheet>
                """);

            var columnWidths = headers.Select(header => GetColumnWidth(header)).ToArray();
            var sheetData = new XElement(Spreadsheet + "sheetData", WriteRow(headers, 1, columnWidths));
            int rowNumber = 2;
            foreach (var row in rows)
            {
                sheetData.Add(WriteRow(row, rowNumber++, columnWidths));
            }

            var columns = new XElement(Spreadsheet + "cols", columnWidths.Select((width, index) =>
                new XElement(Spreadsheet + "col", new XAttribute("min", index + 1), new XAttribute("max", index + 1),
                    new XAttribute("width", width), new XAttribute("customWidth", 1))));
            var worksheetPart = new XElement(Spreadsheet + "worksheet", columns, sheetData);
            WritePart(workbook, "xl/worksheets/sheet1.xml", worksheetPart.ToString(SaveOptions.DisableFormatting));
        }

        memory.Position = 0;
        return memory;
    }

    private static XElement WriteRow(object?[] values, int rowNumber, int[] columnWidths)
    {
        var row = new XElement(Spreadsheet + "row", new XAttribute("r", rowNumber));
        for (int column = 0; column < values.Length; column++)
        {
            if (values[column] is not { } value)
            {
                continue;
            }

            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            columnWidths[column] = Math.Max(columnWidths[column], GetColumnWidth(text));

            var cell = new XElement(Spreadsheet + "c", new XAttribute("r", $"{(char)('A' + column)}{rowNumber}"));
            if (rowNumber == 1)
            {
                cell.SetAttributeValue("s", 1);
            }

            switch (value)
            {
                case bool flag:
                    cell.SetAttributeValue("t", "b");
                    cell.Add(new XElement(Spreadsheet + "v", flag ? "1" : "0"));
                    break;
                case double:
                    cell.Add(new XElement(Spreadsheet + "v", text));
                    break;
                default:
                    cell.SetAttributeValue("t", "inlineStr");
                    var encoded = CharactersToEncode.Replace(text, match => match.Length == 1
                        ? $"_x{(int)match.Value[0]:X4}_"
                        : "_x005F_" + match.Value[1..]);
                    cell.Add(new XElement(Spreadsheet + "is",
                        new XElement(Spreadsheet + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), encoded)));
                    break;
            }

            row.Add(cell);
        }

        return row;
    }

    private static int GetColumnWidth(string value) => Math.Clamp(value.Length + 3, 10, 60);

    private static void WritePart(ZipArchive archive, string name, string value)
    {
        using var stream = archive.CreateEntry(name).Open();
        using var writer = new StreamWriter(stream);
        writer.Write(value);
    }
}
