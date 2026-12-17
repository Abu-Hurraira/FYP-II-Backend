using System.IO.Compression;
using System.Net;
using System.Text;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Builds the Award List Word document (official marks sheet of a course for the exam branch).
/// </summary>
public static class AwardListWordGenerator
{
    /// <summary>
    /// Header details of the award list (course, credit hours, instructor, semester ...).
    /// </summary>
    public sealed record HeaderInfo(
        string CourseCode,
        string CourseTitle,
        string CreditHoursDisplay,
        string Instructor,
        string Semester,
        string Discipline,
        string Section);

    /// <summary>One student's row: marks per component, totals, grade and quality points.</summary>
    public sealed record StudentRow(
        int SrNo,
        string RegNo,
        string Name,
        decimal Mid,
        decimal Hw,
        decimal Final,
        decimal TheoryTotal,
        decimal PracScore,
        decimal GrandTotal,
        string InWords,
        string Grade,
        decimal QPoint);

    /// <summary>Maximum marks of each component (shown in the column headers).</summary>
    public sealed record MaxMarks(
        decimal Mid,
        decimal Hw,
        decimal Final,
        decimal Theory,
        decimal Prac,
        decimal Grand);

    /// <summary>Returns the .docx bytes of the award list.</summary>
    public static byte[] Generate(
        HeaderInfo header,
        MaxMarks max,
        IReadOnlyList<StudentRow> students,
        int absentCount)
    {
        var documentXml = BuildDocumentXml(header, max, students, absentCount);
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

    /// <summary>Writes one XML part into the .docx zip package.</summary>
    private static void WriteEntry(ZipArchive zip, string name, string xml)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(xml);
    }

    /// <summary>
    /// Builds the main document XML (title, meta table, results table, grade summary, signatures).
    /// </summary>
    private static string BuildDocumentXml(
        HeaderInfo header,
        MaxMarks max,
        IReadOnlyList<StudentRow> students,
        int absentCount)
    {
        var appeared = students.Count;
        var gradeCounts = students
            .GroupBy(s => (s.Grade ?? "F").Trim().ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.Count());

        string CountOf(string grade) =>
            gradeCounts.TryGetValue(grade, out var n) ? n.ToString() : "0";

        var sb = new StringBuilder();
        sb.Append("""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
            <w:body>
            """);

        sb.Append(Paragraph("PMAS Arid Agriculture University Rawalpindi", bold: true, size: 28, align: "center", after: 40));
        sb.Append(Paragraph("AWARD LIST", bold: true, size: 24, align: "center", after: 160, underline: true));

        sb.Append(BuildMetaTable(header));
        sb.Append(Paragraph(string.Empty, bold: false, size: 16, align: "left", after: 80));
        sb.Append(BuildResultsTable(max, students));

        sb.Append(Paragraph(
            $"Grading Summary : ( Total Students Appeared : {appeared}   Absent : {Math.Max(absentCount, 0)} )",
            bold: true,
            size: 18,
            align: "left",
            after: 40));
        sb.Append(Paragraph(
            $"A: {CountOf("A")}    B: {CountOf("B")}    C: {CountOf("C")}    D: {CountOf("D")}    F: {CountOf("F")}",
            bold: true,
            size: 18,
            align: "left",
            after: 200));

        sb.Append(Paragraph(
            "FOR THE USE OF CONTROLLER'S AND EXAMINATION BRANCH",
            bold: true,
            size: 16,
            align: "left",
            after: 160));
        sb.Append(Paragraph(
            "Checked By _______________     Received By _______________     Teacher's Signature _______________     Date _______________",
            bold: false,
            size: 16,
            align: "left",
            after: 0));

        // Landscape A4
        sb.Append("""
            <w:sectPr>
              <w:pgSz w:w="15840" w:h="12240" w:orient="landscape"/>
              <w:pgMar w:top="540" w:right="540" w:bottom="540" w:left="540"/>
            </w:sectPr>
            </w:body>
            </w:document>
            """);
        return sb.ToString();
    }

    /// <summary>Table with course details on the left and right.</summary>
    private static string BuildMetaTable(HeaderInfo header)
    {
        var left = new[]
        {
            ("Course No :", header.CourseCode),
            ("Course :", (header.CourseTitle ?? string.Empty).ToUpperInvariant()),
            ("Credit Hrs :", header.CreditHoursDisplay)
        };
        var right = new[]
        {
            ("Instructor :", (header.Instructor ?? string.Empty).ToUpperInvariant()),
            ("Semester :", (header.Semester ?? string.Empty).ToUpperInvariant()),
            ("Discipline :", (header.Discipline ?? string.Empty).ToUpperInvariant()),
            ("Section :", header.Section)
        };

        var rows = Math.Max(left.Length, right.Length);
        var sb = new StringBuilder();
        sb.Append(StartTable(borders: false));
        for (var i = 0; i < rows; i++)
        {
            sb.Append("<w:tr>");
            if (i < left.Length)
            {
                sb.Append(MetaLabelCell(left[i].Item1, 1800));
                sb.Append(MetaValueCell(left[i].Item2, 5200));
            }
            else
            {
                sb.Append(MetaLabelCell(string.Empty, 1800));
                sb.Append(MetaValueCell(string.Empty, 5200));
            }

            if (i < right.Length)
            {
                sb.Append(MetaLabelCell(right[i].Item1, 1800));
                sb.Append(MetaValueCell(right[i].Item2, 5200));
            }
            else
            {
                sb.Append(MetaLabelCell(string.Empty, 1800));
                sb.Append(MetaValueCell(string.Empty, 5200));
            }

            sb.Append("</w:tr>");
        }

        sb.Append("</w:tbl>");
        return sb.ToString();
    }

    /// <summary>The main results table with one row per student.</summary>
    private static string BuildResultsTable(MaxMarks max, IReadOnlyList<StudentRow> students)
    {
        const int sr = 700;
        const int reg = 1700;
        const int name = 2600;
        const int mid = 900;
        const int hw = 900;
        const int final = 1000;
        const int theory = 1000;
        const int prac = 1000;
        const int grand = 1100;
        const int words = 1600;
        const int grade = 700;
        const int qpt = 900;

        var sb = new StringBuilder();
        sb.Append(StartTable(borders: true));

        // Header row 1
        sb.Append("<w:tr>");
        sb.Append(HeaderCell("Sr No.", sr, vMergeRestart: true));
        sb.Append(HeaderCell("Reg No.", reg, vMergeRestart: true));
        sb.Append(HeaderCell("Name of Student", name, vMergeRestart: true));
        sb.Append(HeaderCell("THEORY", mid + hw + final + theory, colSpan: 4));
        sb.Append(HeaderCell("Prac Score", prac));
        sb.Append(HeaderCell("Grand Total", grand));
        sb.Append(HeaderCell("In Words", words, vMergeRestart: true));
        sb.Append(HeaderCell("Grade", grade, vMergeRestart: true));
        sb.Append(HeaderCell("Q Points", qpt, vMergeRestart: true));
        sb.Append("</w:tr>");

        // Header row 2 — continue vertical merges for fixed columns
        sb.Append("<w:tr>");
        sb.Append(HeaderCell(string.Empty, sr, vMergeContinue: true));
        sb.Append(HeaderCell(string.Empty, reg, vMergeContinue: true));
        sb.Append(HeaderCell(string.Empty, name, vMergeContinue: true));
        sb.Append(HeaderCell("Mid", mid));
        sb.Append(HeaderCell("HW", hw));
        sb.Append(HeaderCell("Final", final));
        sb.Append(HeaderCell("Total", theory));
        sb.Append(HeaderCell("out of", prac));
        sb.Append(HeaderCell("out of", grand));
        sb.Append(HeaderCell(string.Empty, words, vMergeContinue: true));
        sb.Append(HeaderCell(string.Empty, grade, vMergeContinue: true));
        sb.Append(HeaderCell(string.Empty, qpt, vMergeContinue: true));
        sb.Append("</w:tr>");

        // Header row 3 — max marks
        sb.Append("<w:tr>");
        sb.Append(HeaderCell(string.Empty, sr, vMergeContinue: true));
        sb.Append(HeaderCell(string.Empty, reg, vMergeContinue: true));
        sb.Append(HeaderCell(string.Empty, name, vMergeContinue: true));
        sb.Append(HeaderCell(Fmt(max.Mid), mid));
        sb.Append(HeaderCell(Fmt(max.Hw), hw));
        sb.Append(HeaderCell(Fmt(max.Final), final));
        sb.Append(HeaderCell(Fmt(max.Theory), theory));
        sb.Append(HeaderCell(Fmt(max.Prac), prac));
        sb.Append(HeaderCell(Fmt(max.Grand), grand));
        sb.Append(HeaderCell(string.Empty, words, vMergeContinue: true));
        sb.Append(HeaderCell(string.Empty, grade, vMergeContinue: true));
        sb.Append(HeaderCell(string.Empty, qpt, vMergeContinue: true));
        sb.Append("</w:tr>");

        foreach (var s in students)
        {
            var fail = string.Equals(s.Grade, "F", StringComparison.OrdinalIgnoreCase);
            sb.Append("<w:tr>");
            sb.Append(BodyCell(s.SrNo.ToString(), sr, align: "center"));
            sb.Append(BodyCell(s.RegNo, reg, align: "center"));
            sb.Append(BodyCell((s.Name ?? string.Empty).ToUpperInvariant(), name, align: "left"));
            sb.Append(BodyCell(Fmt(s.Mid), mid, align: "center"));
            sb.Append(BodyCell(Fmt(s.Hw), hw, align: "center"));
            sb.Append(BodyCell(Fmt(s.Final), final, align: "center"));
            sb.Append(BodyCell(Fmt(s.TheoryTotal), theory, align: "center", bold: true));
            sb.Append(BodyCell(Fmt(s.PracScore), prac, align: "center"));
            sb.Append(BodyCell(Fmt(s.GrandTotal), grand, align: "center", bold: true));
            sb.Append(BodyCell((s.InWords ?? string.Empty).ToUpperInvariant(), words, align: "left"));
            sb.Append(BodyCell(
                (s.Grade ?? string.Empty).ToUpperInvariant(),
                grade,
                align: "center",
                bold: true,
                blackFill: fail));
            sb.Append(BodyCell(s.QPoint.ToString("0.00"), qpt, align: "center"));
            sb.Append("</w:tr>");
        }

        sb.Append("</w:tbl>");
        return sb.ToString();
    }

    /// <summary>XML that opens a table, with or without borders.</summary>
    private static string StartTable(bool borders) =>
        borders
            ? """
              <w:tbl>
                <w:tblPr>
                  <w:tblW w:w="5000" w:type="pct"/>
                  <w:tblBorders>
                    <w:top w:val="single" w:sz="12" w:space="0" w:color="000000"/>
                    <w:left w:val="single" w:sz="12" w:space="0" w:color="000000"/>
                    <w:bottom w:val="single" w:sz="12" w:space="0" w:color="000000"/>
                    <w:right w:val="single" w:sz="12" w:space="0" w:color="000000"/>
                    <w:insideH w:val="single" w:sz="8" w:space="0" w:color="000000"/>
                    <w:insideV w:val="single" w:sz="8" w:space="0" w:color="000000"/>
                  </w:tblBorders>
                </w:tblPr>
              """
            : """
              <w:tbl>
                <w:tblPr>
                  <w:tblW w:w="5000" w:type="pct"/>
                  <w:tblBorders>
                    <w:top w:val="nil"/>
                    <w:left w:val="nil"/>
                    <w:bottom w:val="nil"/>
                    <w:right w:val="nil"/>
                    <w:insideH w:val="nil"/>
                    <w:insideV w:val="nil"/>
                  </w:tblBorders>
                </w:tblPr>
              """;

    /// <summary>XML of a header cell (can span columns or merge vertically).</summary>
    private static string HeaderCell(
        string text,
        int width,
        int colSpan = 1,
        bool vMergeRestart = false,
        bool vMergeContinue = false)
    {
        var tcPr = new StringBuilder();
        tcPr.Append($"<w:tcW w:w=\"{width}\" w:type=\"dxa\"/>");
        if (colSpan > 1)
        {
            tcPr.Append($"<w:gridSpan w:val=\"{colSpan}\"/>");
        }

        if (vMergeRestart)
        {
            tcPr.Append("<w:vMerge w:val=\"restart\"/>");
        }
        else if (vMergeContinue)
        {
            tcPr.Append("<w:vMerge/>");
        }

        tcPr.Append("""
            <w:shd w:val="clear" w:color="auto" w:fill="F2F2F2"/>
            <w:vAlign w:val="center"/>
            """);

        return $"""
            <w:tc>
              <w:tcPr>{tcPr}</w:tcPr>
              <w:p>
                <w:pPr><w:jc w:val="center"/></w:pPr>
                <w:r>
                  <w:rPr><w:b/><w:sz w:val="16"/><w:szCs w:val="16"/></w:rPr>
                  <w:t xml:space="preserve">{Esc(text)}</w:t>
                </w:r>
              </w:p>
            </w:tc>
            """;
    }

    /// <summary>XML of a body cell (alignment, bold, optional black fill).</summary>
    private static string BodyCell(
        string text,
        int width,
        string align,
        bool bold = false,
        bool blackFill = false)
    {
        var fill = blackFill
            ? """<w:shd w:val="clear" w:color="auto" w:fill="000000"/>"""
            : string.Empty;
        var color = blackFill ? """<w:color w:val="FFFFFF"/>""" : string.Empty;
        var boldTag = bold || blackFill ? "<w:b/>" : string.Empty;
        return $"""
            <w:tc>
              <w:tcPr>
                <w:tcW w:w="{width}" w:type="dxa"/>
                {fill}
                <w:vAlign w:val="center"/>
              </w:tcPr>
              <w:p>
                <w:pPr><w:jc w:val="{align}"/></w:pPr>
                <w:r>
                  <w:rPr>{boldTag}{color}<w:sz w:val="15"/><w:szCs w:val="15"/></w:rPr>
                  <w:t xml:space="preserve">{Esc(text)}</w:t>
                </w:r>
              </w:p>
            </w:tc>
            """;
    }

    /// <summary>XML of a meta label cell.</summary>
    private static string MetaLabelCell(string text, int width) =>
        $"""
        <w:tc>
          <w:tcPr><w:tcW w:w="{width}" w:type="dxa"/></w:tcPr>
          <w:p>
            <w:r>
              <w:rPr><w:b/><w:sz w:val="16"/><w:szCs w:val="16"/></w:rPr>
              <w:t xml:space="preserve">{Esc(text)}</w:t>
            </w:r>
          </w:p>
        </w:tc>
        """;

    /// <summary>XML of a meta value cell.</summary>
    private static string MetaValueCell(string text, int width) =>
        $"""
        <w:tc>
          <w:tcPr><w:tcW w:w="{width}" w:type="dxa"/></w:tcPr>
          <w:p>
            <w:r>
              <w:rPr><w:b/><w:sz w:val="16"/><w:szCs w:val="16"/></w:rPr>
              <w:t xml:space="preserve">{Esc(text)}</w:t>
            </w:r>
          </w:p>
        </w:tc>
        """;

    /// <summary>XML of one formatted paragraph.</summary>
    private static string Paragraph(
        string text,
        bool bold,
        int size,
        string align,
        int after,
        bool underline = false)
    {
        var extra = (bold ? "<w:b/>" : "") + (underline ? "<w:u w:val=\"single\"/>" : "");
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

    /// <summary>Shows a number without decimals when whole, else with 2 decimals.</summary>
    private static string Fmt(decimal value) =>
        value == decimal.Truncate(value) ? value.ToString("0") : value.ToString("0.00");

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
