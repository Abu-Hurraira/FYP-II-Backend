using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Opens an uploaded import file as a workbook. Excel (.xlsx) is read as-is; a Word document (.docx)
/// has its data table copied into a one-sheet workbook, so every Excel importer accepts Word too.
/// </summary>
public static class ImportWorkbook
{
    public const string SupportedHint = "Excel (.xlsx) or Word (.docx)";

    /// <summary>True for file names ending in .xlsx or .docx.</summary>
    public static bool IsSupported(string? fileName)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty);
        return string.Equals(ext, ".xlsx", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(ext, ".docx", StringComparison.OrdinalIgnoreCase);
    }

    public static string UnsupportedMessage => $"Only {SupportedHint} files are supported.";

    /// <summary>
    /// Opens an uploaded file as an Excel workbook; a Word file's data table is copied into a one-sheet
    /// workbook first.
    /// </summary>
    public static XLWorkbook Open(Stream stream, string? fileName)
    {
        if (!string.Equals(Path.GetExtension(fileName ?? string.Empty), ".docx", StringComparison.OrdinalIgnoreCase))
            return new XLWorkbook(stream);

        var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Data");
        var rows = ReadWordTable(stream);
        for (var r = 0; r < rows.Count; r++)
        {
            for (var c = 0; c < rows[r].Count; c++)
            {
                if (!string.IsNullOrEmpty(rows[r][c]))
                    sheet.Cell(r + 1, c + 1).SetValue(rows[r][c]); // always text, like a typed Excel cell
            }
        }
        return workbook;
    }

    /// <summary>
    /// The document's data table as rows of cell text, header first. Tables split across pages
    /// (same column count) are joined and repeated header rows dropped. Title rows above the
    /// header (one filled cell) are skipped. Without any table, tab-separated lines are used.
    /// </summary>
    private static List<List<string>> ReadWordTable(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        copy.Position = 0;

        using var doc = WordprocessingDocument.Open(copy, false);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body == null) return new List<List<string>>();

        var tables = body.Descendants<W.Table>()
            .Where(t => !t.Ancestors<W.Table>().Any())
            .Select(ReadTable)
            .Where(t => t.Count > 0)
            .ToList();

        if (tables.Count == 0)
            return ReadTabSeparatedLines(body);

        // The data table is the column-width group holding the most rows.
        var best = tables
            .GroupBy(t => t.Max(r => r.Count))
            .OrderByDescending(g => g.Sum(t => t.Count))
            .First()
            .ToList();

        var result = new List<List<string>>();
        List<string>? header = null;
        foreach (var table in best)
        {
            var start = 0;
            if (header == null)
            {
                while (start < table.Count - 1 && table[start].Count(v => v.Length > 0) <= 1)
                    start++;
                header = table[start];
                result.Add(header);
                start++;
            }

            for (var i = start; i < table.Count; i++)
            {
                var row = table[i];
                if (row.All(v => v.Length == 0)) continue;
                if (SameRow(row, header)) continue; // header repeated on the next page
                result.Add(row);
            }
        }
        return result;
    }

    /// <summary>
    /// Reads one Word table as rows of cell text. Merged cells are filled from the cell above and spanned
    /// cells padded.
    /// </summary>
    private static List<List<string>> ReadTable(W.Table table)
    {
        var rows = new List<List<string>>();
        List<string>? previous = null;
        foreach (var tr in table.Elements<W.TableRow>())
        {
            var row = new List<string>();
            foreach (var tc in tr.Elements<W.TableCell>())
            {
                var props = tc.TableCellProperties;
                var span = Math.Max(1, props?.GridSpan?.Val?.Value ?? 1);
                var vMerge = props?.VerticalMerge;
                var continuesAbove = vMerge != null &&
                    (vMerge.Val == null || vMerge.Val.Value == W.MergedCellValues.Continue);

                var col = row.Count;
                var text = continuesAbove && previous != null && col < previous.Count
                    ? previous[col]                       // vertically merged: same value as above
                    : CellText(tc);

                row.Add(text);
                for (var s = 1; s < span; s++) row.Add(string.Empty);
            }
            rows.Add(row);
            previous = row;
        }
        return rows;
    }

    /// <summary>Text of one Word table cell (its paragraphs joined by spaces).</summary>
    private static string CellText(W.TableCell cell)
    {
        var parts = cell.Elements<W.Paragraph>()
            .Select(p => string.Concat(p.Descendants<W.Text>().Select(t => t.Text)))
            .Where(s => !string.IsNullOrWhiteSpace(s));
        return Clean(string.Join(" ", parts));
    }

    /// <summary>
    /// Fallback when the Word file has no table: each line that contains tabs becomes a row.
    /// </summary>
    private static List<List<string>> ReadTabSeparatedLines(W.Body body)
    {
        var rows = new List<List<string>>();
        foreach (var p in body.Elements<W.Paragraph>())
        {
            var line = string.Concat(p.Descendants().Select(e => e switch
            {
                W.Text t => t.Text,
                W.TabChar => "\t",
                _ => string.Empty
            }));
            if (!line.Contains('\t')) continue;
            rows.Add(line.Split('\t').Select(Clean).ToList());
        }
        return rows;
    }

    /// <summary>Collapses repeated spaces and non-breaking spaces into single spaces.</summary>
    private static string Clean(string value) =>
        string.Join(" ", (value ?? string.Empty).Replace(' ', ' ')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// True when two rows have the same cells (used to drop a header repeated on the next page).
    /// </summary>
    private static bool SameRow(List<string> a, List<string> b) =>
        a.Count == b.Count && a.Zip(b).All(p => string.Equals(p.First, p.Second, StringComparison.OrdinalIgnoreCase));
}
