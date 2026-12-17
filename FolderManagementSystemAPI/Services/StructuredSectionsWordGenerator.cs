using System.IO.Compression;
using System.Net;
using System.Text;

namespace FolderManagementSystemAPI.Services;

/// <summary>Simple Word document with a title, subtitle, and heading + table sections.</summary>
public static class StructuredSectionsWordGenerator
{
    /// <summary>One headed table section of a generated Word document.</summary>
    public sealed record Section(
        string Heading,
        IReadOnlyList<string> Headers,
        IReadOnlyList<IReadOnlyList<string>> Rows);

    /// <summary>
    /// Builds a Word (.docx) file with a title, optional subtitle and several headed table sections.
    /// </summary>
    public static byte[] Generate(
        string title,
        string? subtitle,
        IReadOnlyList<Section> sections)
    {
        var documentXml = BuildDocumentXml(title, subtitle, sections);
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            WriteEntry(zip, "[Content_Types].xml", ContentTypesXml);
            WriteEntry(zip, "_rels/.rels", RelsXml);
            WriteEntry(zip, "word/_rels/document.xml.rels", DocumentRelsXml);
            WriteEntry(zip, "word/document.xml", documentXml);
        }

        return stream.ToArray();
    }

    /// <summary>
    /// Builds a Word (.docx) file with a title, optional subtitle and plain paragraphs.
    /// </summary>
    public static byte[] GenerateParagraphDoc(
        string title,
        string? subtitle,
        IReadOnlyList<string> paragraphs)
    {
        var sb = new StringBuilder();
        sb.Append("""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
            <w:body>
            """);
        sb.Append(Paragraph(title, bold: true, size: 28, align: "center", after: 60));
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            sb.Append(Paragraph(subtitle, bold: false, size: 18, align: "center", after: 200, italic: true));
        }

        foreach (var line in paragraphs)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            sb.Append(Paragraph(line.Trim(), bold: false, size: 20, align: "both", after: 120));
        }

        sb.Append("""
            <w:sectPr>
              <w:pgSz w:w="12240" w:h="15840"/>
              <w:pgMar w:top="720" w:right="720" w:bottom="720" w:left="720"/>
            </w:sectPr>
            </w:body>
            </w:document>
            """);

        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            WriteEntry(zip, "[Content_Types].xml", ContentTypesXml);
            WriteEntry(zip, "_rels/.rels", RelsXml);
            WriteEntry(zip, "word/_rels/document.xml.rels", DocumentRelsXml);
            WriteEntry(zip, "word/document.xml", sb.ToString());
        }

        return stream.ToArray();
    }

    /// <summary>Writes one XML part into the .docx zip package.</summary>
    private static void WriteEntry(ZipArchive zip, string name, string xml)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(xml);
    }

    /// <summary>Builds the main document XML (title, subtitle, sections with tables).</summary>
    private static string BuildDocumentXml(
        string title,
        string? subtitle,
        IReadOnlyList<Section> sections)
    {
        var sb = new StringBuilder();
        sb.Append("""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
            <w:body>
            """);
        sb.Append(Paragraph(title, bold: true, size: 28, align: "center", after: 60));
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            sb.Append(Paragraph(subtitle, bold: false, size: 18, align: "center", after: 200, italic: true));
        }

        foreach (var section in sections)
        {
            sb.Append(Paragraph(section.Heading, bold: true, size: 22, align: "left", after: 80));
            sb.Append(BuildSimpleTable(section.Headers, section.Rows));
            sb.Append(Paragraph(string.Empty, bold: false, size: 18, align: "left", after: 120));
        }

        sb.Append("""
            <w:sectPr>
              <w:pgSz w:w="12240" w:h="15840"/>
              <w:pgMar w:top="720" w:right="720" w:bottom="720" w:left="720"/>
            </w:sectPr>
            </w:body>
            </w:document>
            """);
        return sb.ToString();
    }

    /// <summary>Builds the XML of one table with a header row and body rows.</summary>
    private static string BuildSimpleTable(
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var colCount = Math.Max(headers.Count, 1);
        var width = 10080 / colCount;
        var sb = new StringBuilder();
        sb.Append("""
            <w:tbl>
              <w:tblPr>
                <w:tblW w:w="5000" w:type="pct"/>
                <w:tblBorders>
                  <w:top w:val="single" w:sz="8" w:space="0" w:color="000000"/>
                  <w:left w:val="single" w:sz="8" w:space="0" w:color="000000"/>
                  <w:bottom w:val="single" w:sz="8" w:space="0" w:color="000000"/>
                  <w:right w:val="single" w:sz="8" w:space="0" w:color="000000"/>
                  <w:insideH w:val="single" w:sz="8" w:space="0" w:color="000000"/>
                  <w:insideV w:val="single" w:sz="8" w:space="0" w:color="000000"/>
                </w:tblBorders>
              </w:tblPr>
            """);
        sb.Append("<w:tr>");
        foreach (var header in headers)
        {
            sb.Append($"""
                <w:tc>
                  <w:tcPr>
                    <w:tcW w:w="{width}" w:type="dxa"/>
                    <w:shd w:val="clear" w:color="auto" w:fill="D9D9D9"/>
                    <w:vAlign w:val="center"/>
                  </w:tcPr>
                  <w:p>
                    <w:pPr><w:jc w:val="center"/></w:pPr>
                    <w:r>
                      <w:rPr><w:b/><w:sz w:val="18"/><w:szCs w:val="18"/></w:rPr>
                      <w:t xml:space="preserve">{Esc(header)}</w:t>
                    </w:r>
                  </w:p>
                </w:tc>
                """);
        }

        sb.Append("</w:tr>");

        foreach (var row in rows)
        {
            sb.Append("<w:tr>");
            for (var i = 0; i < colCount; i++)
            {
                var text = i < row.Count ? row[i] ?? string.Empty : string.Empty;
                var align = i == 0 ? "left" : "center";
                sb.Append($"""
                    <w:tc>
                      <w:tcPr>
                        <w:tcW w:w="{width}" w:type="dxa"/>
                        <w:vAlign w:val="center"/>
                      </w:tcPr>
                      <w:p>
                        <w:pPr><w:jc w:val="{align}"/></w:pPr>
                        <w:r>
                          <w:rPr><w:sz w:val="16"/><w:szCs w:val="16"/></w:rPr>
                          <w:t xml:space="preserve">{Esc(text)}</w:t>
                        </w:r>
                      </w:p>
                    </w:tc>
                    """);
            }

            sb.Append("</w:tr>");
        }

        sb.Append("</w:tbl>");
        return sb.ToString();
    }

    /// <summary>
    /// Builds the XML of one formatted paragraph (bold, size, alignment, spacing, italic).
    /// </summary>
    private static string Paragraph(
        string text,
        bool bold,
        int size,
        string align,
        int after,
        bool italic = false)
    {
        var extra = (bold ? "<w:b/>" : "") + (italic ? "<w:i/>" : "");
        return $"""
            <w:p>
              <w:pPr>
                <w:jc w:val="{align}"/>
                <w:spacing w:after="{after}"/>
              </w:pPr>
              <w:r>
                <w:rPr>{extra}<w:sz w:val="{size}"/><w:szCs w:val="{size}"/></w:rPr>
                <w:t xml:space="preserve">{Esc(text)}</w:t>
              </w:r>
            </w:p>
            """;
    }

    private static string Esc(string value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private const string ContentTypesXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
          <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
          <Default Extension="xml" ContentType="application/xml"/>
          <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
        </Types>
        """;

    private const string RelsXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
        </Relationships>
        """;

    private const string DocumentRelsXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"/>
        """;
}
