using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using FolderManagementSystemAPI.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WebApplication1.Models.TeacherScaffold;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// When Best + Average + Worst samples exist for an assessment,
/// builds one combined PDF and saves it under i-Samples (bucket).
/// </summary>
public class AssessmentSamplePackService
{
    public const string PurposeSamplesPack = "Samples Pack";
    public const string CombinedRemarkPrefix = "CombinedSamples;AssessmentID=";

    public const string PurposeBestSample = "Best Sample";
    public const string PurposeAverageSample = "Average Sample";
    public const string PurposeWorstSample = "Worst Sample";

    private static readonly string[] SamplePurposes =
    [
        PurposeBestSample,
        PurposeAverageSample,
        PurposeWorstSample
    ];

    private readonly FolderManagementDbContext _context;
    private readonly AssessmentFolderSyncService _folderSync;
    private readonly IWebHostEnvironment _environment;
    private readonly string _connectionString;

    static AssessmentSamplePackService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <summary>
    /// Keeps the database context, folder sync service and web environment (for file paths).
    /// </summary>
    public AssessmentSamplePackService(
        FolderManagementDbContext context,
        AssessmentFolderSyncService folderSync,
        IWebHostEnvironment environment)
    {
        _context = context;
        _folderSync = folderSync;
        _environment = environment;
        _connectionString = _context.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Database connection string not found.");
    }

    /// <summary>
    /// When best, average and worst samples all exist for an assessment, builds one combined PDF/Word pack
    /// and puts it in the Samples folder, replacing the older pack.
    /// </summary>
    public async Task TryPublishCombinedSamplesAsync(int assessmentId, int teacherUserId)
    {
        var assessment = await _context.Assessments
            .AsNoTracking()
            .Include(a => a.AssessmentType)
            .FirstOrDefaultAsync(a => a.AssessmentId == assessmentId);
        if (assessment?.AssessmentType == null)
        {
            return;
        }

        var offeredCourse = await _context.OfferedCourses
            .AsNoTracking()
            .Include(oc => oc.Course)
            .FirstOrDefaultAsync(oc => oc.OfferedCourseId == assessment.OfferedCourseId);
        if (offeredCourse?.Course == null)
        {
            return;
        }

        var links = await _context.AssessmentFiles
            .AsNoTracking()
            .Include(af => af.File)
            .Where(af => af.AssessmentId == assessmentId && SamplePurposes.Contains(af.FilePurpose))
            .ToListAsync();

        var best = links.FirstOrDefault(l => l.FilePurpose == PurposeBestSample);
        var average = links.FirstOrDefault(l => l.FilePurpose == PurposeAverageSample);
        var worst = links.FirstOrDefault(l => l.FilePurpose == PurposeWorstSample);
        if (best?.File == null || average?.File == null || worst?.File == null)
        {
            return;
        }

        var samples = new[]
        {
            ("Best Sample", best.File),
            ("Average Sample", average.File),
            ("Worst Sample", worst.File)
        };

        var typePrefix = assessment.AssessmentType.AssessmentTypeName switch
        {
            "Quiz" => "Quiz",
            "Mid" => "Mid Exam",
            "Final" => "Final Exam",
            _ => "Assignment"
        };
        var assessmentNo = assessment.AssessmentNo ?? assessment.AssessmentId;
        var courseCode = offeredCourse.Course.CourseCode ?? typePrefix;
        var title = $"{typePrefix} {assessmentNo} — Best / Average / Worst Samples";
        var subtitle = $"{courseCode} · {offeredCourse.Course.CourseTitle} · {assessment.Title}";

        byte[] packBytes;
        string packFileName;
        try
        {
            packBytes = BuildCombinedPdf(title, subtitle, samples);
            packFileName = Sanitize($"{typePrefix.Replace(" ", "")}{assessmentNo}_Samples.pdf");
        }
        catch
        {
            packBytes = BuildCombinedDocx(title, subtitle, samples);
            packFileName = Sanitize($"{typePrefix.Replace(" ", "")}{assessmentNo}_Samples.docx");
        }

        var bucket = AssessmentFolderLayout.ResolveBucket(assessment.AssessmentType.AssessmentTypeName);
        var directory = await _folderSync.EnsureBucketDirectoryAsync(
            offeredCourse.OfferedCourseId,
            teacherUserId,
            "i",
            bucket);

        var relativeFilePath = $"{directory.DirectoryPath}/{packFileName}";
        var fileCategory = $"{typePrefix} Samples Pack";
        var remarks = $"{CombinedRemarkPrefix}{assessmentId}";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        // Remove prior combined pack for this assessment in this bucket (or same path).
        var prior = new SqlCommand(@"
            SELECT FileID, FilePath
            FROM CourseFolderFiles
            WHERE DirectoryID = @DirectoryID
              AND (
                    Remarks = @Remarks
                    OR FileName = @FileName
                    OR (FileCategory = @FileCategory AND Remarks LIKE @RemarksLike)
                  );
        ", connection);
        prior.Parameters.AddWithValue("@DirectoryID", directory.DirectoryId);
        prior.Parameters.AddWithValue("@Remarks", remarks);
        prior.Parameters.AddWithValue("@FileName", packFileName);
        prior.Parameters.AddWithValue("@FileCategory", fileCategory);
        prior.Parameters.AddWithValue("@RemarksLike", CombinedRemarkPrefix + assessmentId + "%");

        var toDelete = new List<(int FileId, string Path)>();
        await using (var reader = await prior.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                toDelete.Add((
                    Convert.ToInt32(reader["FileID"]),
                    Convert.ToString(reader["FilePath"]) ?? string.Empty));
            }
        }

        foreach (var item in toDelete)
        {
            FolderStoragePath.DeleteExistingFiles(_environment, item.Path);
            var delete = new SqlCommand("DELETE FROM CourseFolderFiles WHERE FileID = @FileID;", connection);
            delete.Parameters.AddWithValue("@FileID", item.FileId);
            await delete.ExecuteNonQueryAsync();
        }

        FolderStoragePath.WriteAllBytes(_environment, relativeFilePath, packBytes);

        var insert = new SqlCommand(@"
            INSERT INTO CourseFolderFiles
            (
                DirectoryID,
                UploadedByUserID,
                FileName,
                FilePath,
                FileCategory,
                Remarks
            )
            VALUES
            (
                @DirectoryID,
                @UploadedByUserID,
                @FileName,
                @FilePath,
                @FileCategory,
                @Remarks
            );
        ", connection);
        insert.Parameters.AddWithValue("@DirectoryID", directory.DirectoryId);
        insert.Parameters.AddWithValue("@UploadedByUserID", teacherUserId);
        insert.Parameters.AddWithValue("@FileName", packFileName);
        insert.Parameters.AddWithValue("@FilePath", relativeFilePath);
        insert.Parameters.AddWithValue("@FileCategory", fileCategory);
        insert.Parameters.AddWithValue("@Remarks", remarks);
        await insert.ExecuteNonQueryAsync();

        // Drop unlinked leftover Best/Average/Worst copies from visible Samples buckets.
        // Linked originals stay in _SampleStaging (or legacy paths) for the assessment screen.
        await PurgeUnlinkedIndividualSamplesFromBucketsAsync(
            connection,
            offeredCourse.OfferedCourseId,
            assessmentId);
    }

    /// <summary>
    /// Removes leftover single best/average/worst copies that are no longer linked to an assessment from the
    /// Samples folders.
    /// </summary>
    private async Task PurgeUnlinkedIndividualSamplesFromBucketsAsync(
        SqlConnection connection,
        int offeredCourseId,
        int assessmentId)
    {
        var find = new SqlCommand(@"
            SELECT f.FileID, f.FilePath
            FROM CourseFolderFiles f
            INNER JOIN CourseFolderDirectories d ON d.DirectoryID = f.DirectoryID
            INNER JOIN CourseFolders cf ON cf.CourseFolderID = d.CourseFolderID
            LEFT JOIN CourseFolderTemplateItems t ON t.TemplateItemID = d.TemplateItemID
            LEFT JOIN CourseFolderDirectories p ON p.DirectoryID = d.ParentDirectoryID
            LEFT JOIN CourseFolderTemplateItems pt ON pt.TemplateItemID = p.TemplateItemID
            WHERE cf.OfferedCourseID = @OfferedCourseID
              AND COALESCE(t.TemplateCode, pt.TemplateCode) = 'i'
              AND ISNULL(d.DirectoryName, '') <> @StagingName
              AND (
                    f.FileCategory LIKE '% Best Sample'
                    OR f.FileCategory LIKE '% Average Sample'
                    OR f.FileCategory LIKE '% Worst Sample'
                  )
              AND f.Remarks LIKE @AssessmentRemark
              AND NOT EXISTS (SELECT 1 FROM AssessmentFiles af WHERE af.FileID = f.FileID);
        ", connection);
        find.Parameters.AddWithValue("@OfferedCourseID", offeredCourseId);
        find.Parameters.AddWithValue("@StagingName", AssessmentFolderLayout.SampleStagingFolderName);
        find.Parameters.AddWithValue("@AssessmentRemark", $"%AssessmentID={assessmentId}%");

        var toDelete = new List<(int FileId, string Path)>();
        await using (var reader = await find.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                toDelete.Add((
                    Convert.ToInt32(reader["FileID"]),
                    Convert.ToString(reader["FilePath"]) ?? string.Empty));
            }
        }

        foreach (var item in toDelete)
        {
            FolderStoragePath.DeleteExistingFiles(_environment, item.Path);
            var delete = new SqlCommand("DELETE FROM CourseFolderFiles WHERE FileID = @FileID;", connection);
            delete.Parameters.AddWithValue("@FileID", item.FileId);
            await delete.ExecuteNonQueryAsync();
        }
    }

    /// <summary>Builds the combined samples PDF: one headed section per sample (label, original file name, its content).</summary>
    private byte[] BuildCombinedPdf(
        string title,
        string subtitle,
        IReadOnlyList<(string Label, CourseFolderFile File)> samples)
    {
        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontFamily(Fonts.Arial).FontSize(11));

                page.Header().Column(col =>
                {
                    col.Item().Text(title).Bold().FontSize(16).FontColor("#1B5E20");
                    col.Item().PaddingTop(2).Text(subtitle).FontSize(10).FontColor(Colors.Grey.Darken2);
                });

                page.Content().PaddingTop(16).Column(column =>
                {
                    column.Spacing(18);
                    column.Item().Text(
                            "This pack is created automatically when Best, Average, and Worst samples are all uploaded.")
                        .FontSize(9)
                        .Italic()
                        .FontColor(Colors.Grey.Darken1);

                    foreach (var (label, file) in samples)
                    {
                        column.Item().Element(block =>
                        {
                            block.Border(1).BorderColor(Colors.Grey.Medium).Padding(12).Column(inner =>
                            {
                                inner.Spacing(8);
                                inner.Item().Background("#E8F5E9").Padding(6)
                                    .Text(label.ToUpperInvariant()).Bold().FontSize(12).FontColor("#1B5E20");
                                inner.Item().Text($"Original file: {file.FileName}").FontSize(9).FontColor(Colors.Grey.Darken2);

                                var absolute = FolderStoragePath.Resolve(_environment, file.FilePath);
                                if (!System.IO.File.Exists(absolute))
                                {
                                    inner.Item().Text("File missing on disk.").FontColor(Colors.Red.Medium);
                                    return;
                                }

                                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                                if (ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp")
                                {
                                    try
                                    {
                                        inner.Item().MaxHeight(420).Image(absolute).FitArea();
                                    }
                                    catch
                                    {
                                        inner.Item().Text("Could not render this image in the pack.");
                                    }
                                }
                                else if (ext is ".docx")
                                {
                                    var text = ExtractDocxText(absolute);
                                    if (string.IsNullOrWhiteSpace(text))
                                    {
                                        inner.Item().Text("Word sample is stored in the Samples folder (no extractable text).");
                                    }
                                    else
                                    {
                                        foreach (var para in SplitParagraphs(text))
                                        {
                                            inner.Item().Text(para).FontSize(10);
                                        }
                                    }
                                }
                                else if (ext is ".pdf")
                                {
                                    inner.Item().Text(
                                        "PDF sample content is kept as the original file in this Samples folder. " +
                                        "Open the Best / Average / Worst files beside this pack for full pages.");
                                }
                                else if (ext is ".txt" or ".csv")
                                {
                                    var text = System.IO.File.ReadAllText(absolute);
                                    foreach (var para in SplitParagraphs(text))
                                    {
                                        inner.Item().Text(para).FontSize(10);
                                    }
                                }
                                else
                                {
                                    inner.Item().Text(
                                        "This sample type is stored as the original upload in the Samples folder.");
                                }
                            });
                        });
                    }
                });
            });
        }).GeneratePdf();
    }

    /// <summary>Builds the combined samples Word file with each sample's text under its label.</summary>
    private byte[] BuildCombinedDocx(
        string title,
        string subtitle,
        IReadOnlyList<(string Label, CourseFolderFile File)> samples)
    {
        var sb = new StringBuilder();
        sb.Append("""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
            <w:body>
            """);
        sb.Append(P(title, bold: true, size: 28, align: "center", after: 60));
        sb.Append(P(subtitle, bold: false, size: 18, align: "center", after: 120, italic: true));
        sb.Append(P(
            "Auto-generated when Best, Average, and Worst samples were all uploaded.",
            bold: false,
            size: 16,
            align: "left",
            after: 200,
            italic: true));

        foreach (var (label, file) in samples)
        {
            sb.Append(P(label.ToUpperInvariant(), bold: true, size: 22, align: "left", after: 80));
            sb.Append(P($"Original file: {file.FileName}", bold: false, size: 16, align: "left", after: 60));

            var absolute = FolderStoragePath.Resolve(_environment, file.FilePath);
            if (!System.IO.File.Exists(absolute))
            {
                sb.Append(P("File missing on disk.", bold: false, size: 18, align: "left", after: 160));
                continue;
            }

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext is ".docx")
            {
                var text = ExtractDocxText(absolute);
                if (string.IsNullOrWhiteSpace(text))
                {
                    sb.Append(P("Word sample stored in Samples folder (no extractable text).", bold: false, size: 18, align: "left", after: 160));
                }
                else
                {
                    foreach (var para in SplitParagraphs(text))
                    {
                        sb.Append(P(para, bold: false, size: 18, align: "both", after: 80));
                    }
                }
            }
            else if (ext is ".txt" or ".csv")
            {
                foreach (var para in SplitParagraphs(System.IO.File.ReadAllText(absolute)))
                {
                    sb.Append(P(para, bold: false, size: 18, align: "both", after: 80));
                }
            }
            else
            {
                sb.Append(P(
                    "See the original Best / Average / Worst sample files in this Samples folder for full content.",
                    bold: false,
                    size: 18,
                    align: "left",
                    after: 160));
            }

            sb.Append(P(string.Empty, bold: false, size: 18, align: "left", after: 120));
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
            WriteZip(zip, "[Content_Types].xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
                </Types>
                """);
            WriteZip(zip, "_rels/.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
                </Relationships>
                """);
            WriteZip(zip, "word/_rels/document.xml.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"/>
                """);
            WriteZip(zip, "word/document.xml", sb.ToString());
        }

        return stream.ToArray();
    }

    /// <summary>Writes one XML part into the .docx zip package.</summary>
    private static void WriteZip(ZipArchive zip, string name, string xml)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(xml);
    }

    /// <summary>XML of one formatted Word paragraph.</summary>
    private static string P(string text, bool bold, int size, string align, int after, bool italic = false)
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
                <w:t xml:space="preserve">{WebUtility.HtmlEncode(text ?? string.Empty)}</w:t>
              </w:r>
            </w:p>
            """;
    }

    /// <summary>Plain text of a .docx file on disk ("" when it cannot be read).</summary>
    private static string ExtractDocxText(string absolutePath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(absolutePath);
            var entry = zip.GetEntry("word/document.xml");
            if (entry == null)
            {
                return string.Empty;
            }

            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            var xml = reader.ReadToEnd();
            var matches = Regex.Matches(xml, @"<w:t[^>]*>(.*?)</w:t>", RegexOptions.Singleline);
            var sb = new StringBuilder();
            foreach (Match match in matches)
            {
                var piece = WebUtility.HtmlDecode(match.Groups[1].Value);
                if (!string.IsNullOrWhiteSpace(piece))
                {
                    if (sb.Length > 0)
                    {
                        sb.Append(' ');
                    }

                    sb.Append(piece.Trim());
                }
            }

            return sb.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>Splits text into paragraph-sized pieces for the combined document.</summary>
    private static IEnumerable<string> SplitParagraphs(string text)
    {
        var cleaned = Regex.Replace(text ?? string.Empty, @"\s+", " ").Trim();
        if (cleaned.Length == 0)
        {
            yield break;
        }

        const int chunk = 900;
        for (var i = 0; i < cleaned.Length; i += chunk)
        {
            yield return cleaned.Substring(i, Math.Min(chunk, cleaned.Length - i));
        }
    }

    /// <summary>Replaces characters that are not allowed in file names with "-".</summary>
    private static string Sanitize(string value)
    {
        foreach (var ch in Path.GetInvalidFileNameChars())
        {
            value = value.Replace(ch, '-');
        }

        return value.Trim();
    }
}
