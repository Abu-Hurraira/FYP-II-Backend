using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models.TeacherScaffold;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Seeds required empty assessment templates and syncs question PDFs
/// into the master folder (g-Quiz-Assignments-Exams).
/// </summary>
public class AssessmentFolderSyncService
{
    public const string PurposeQuestion = "Question Paper";

    public const int RequiredQuizCount = 8;
    public const int RequiredAssignmentCount = 4;
    public const int RequiredMidCount = 1;
    public const int RequiredFinalCount = 1;
    public const int RequiredFinalLabCount = 2;
    public const string FinalDefaultTitle = "Final Exams";
    public const string FinalTheoryTitle = "Final Theory";
    public const string FinalLabTitle = "Final Lab";

    private readonly FolderManagementDbContext _context;
    private readonly IWebHostEnvironment _environment;
    private readonly string _connectionString;

    /// <summary>
    /// Keeps the database context, web environment (disk paths) and connection string (for direct SQL).
    /// </summary>
    public AssessmentFolderSyncService(
        FolderManagementDbContext context,
        IWebHostEnvironment environment)
    {
        _context = context;
        _environment = environment;
        _connectionString = _context.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Database connection string not found.");
    }

    /// <summary>How many final papers a course needs: 2 (theory + lab) with a lab, else 1.</summary>
    public static int GetRequiredFinalCount(bool hasLab) =>
        hasLab ? RequiredFinalLabCount : RequiredFinalCount;

    /// <summary>
    /// Default title of a final paper: "Final Theory"/"Final Lab" for lab courses, else the single final
    /// title.
    /// </summary>
    public static string GetFinalTitle(int assessmentNo, bool hasLab)
    {
        if (!hasLab)
        {
            return FinalDefaultTitle;
        }

        return assessmentNo == 2 ? FinalLabTitle : FinalTheoryTitle;
    }

    /// <summary>
    /// How many assessments of a type every course must have (quizzes, assignments, mid, finals).
    /// </summary>
    public static int GetRequiredTemplateCount(string assessmentTypeName, bool hasLab = false)
    {
        return assessmentTypeName switch
        {
            AssessmentsControllerTypeNames.Quiz => RequiredQuizCount,
            AssessmentsControllerTypeNames.Assignment => RequiredAssignmentCount,
            AssessmentsControllerTypeNames.Mid => RequiredMidCount,
            AssessmentsControllerTypeNames.Final => GetRequiredFinalCount(hasLab),
            _ => 0
        };
    }

    /// <summary>True when this numbered assessment is one of the required ones (e.g. quiz 1-8).</summary>
    public static bool IsRequiredTemplate(string assessmentTypeName, int? assessmentNo, bool hasLab = false)
    {
        if (assessmentNo is null or <= 0)
        {
            return false;
        }

        return assessmentNo.Value <= GetRequiredTemplateCount(assessmentTypeName, hasLab);
    }

    /// <summary>
    /// Folder file category for an assessment type's question paper (e.g. "Quiz Question").
    /// </summary>
    public static string GetQuestionFileCategory(string assessmentTypeName)
    {
        return assessmentTypeName switch
        {
            AssessmentsControllerTypeNames.Quiz => "Quiz Question",
            AssessmentsControllerTypeNames.Mid => "Mid Exam Question",
            AssessmentsControllerTypeNames.Final => "Final Exam Question",
            _ => "Assignment Question"
        };
    }

    /// <summary>
    /// Creates the required empty assessments of a course (numbered quizzes, assignments, mid and finals)
    /// when they are missing.
    /// </summary>
    public async Task EnsureDefaultTemplatesAsync(int offeredCourseId, int createdByUserId)
    {
        var types = await _context.AssessmentTypes.AsNoTracking().ToListAsync();
        var quizType = types.FirstOrDefault(t => t.AssessmentTypeName == AssessmentsControllerTypeNames.Quiz);
        var assignmentType = types.FirstOrDefault(t => t.AssessmentTypeName == AssessmentsControllerTypeNames.Assignment);
        var midType = types.FirstOrDefault(t => t.AssessmentTypeName == AssessmentsControllerTypeNames.Mid);
        var finalType = types.FirstOrDefault(t => t.AssessmentTypeName == AssessmentsControllerTypeNames.Final);

        if (quizType != null)
        {
            await EnsureNumberedTemplatesAsync(
                offeredCourseId,
                quizType.AssessmentTypeId,
                RequiredQuizCount,
                _ => string.Empty,
                createdByUserId);
            await ClearLegacyNumberedTitlesAsync(
                offeredCourseId,
                quizType.AssessmentTypeId,
                AssessmentsControllerTypeNames.Quiz);
        }

        if (assignmentType != null)
        {
            await EnsureNumberedTemplatesAsync(
                offeredCourseId,
                assignmentType.AssessmentTypeId,
                RequiredAssignmentCount,
                _ => string.Empty,
                createdByUserId);
            await ClearLegacyNumberedTitlesAsync(
                offeredCourseId,
                assignmentType.AssessmentTypeId,
                AssessmentsControllerTypeNames.Assignment);
        }

        if (midType != null)
        {
            await EnsureNumberedTemplatesAsync(
                offeredCourseId,
                midType.AssessmentTypeId,
                RequiredMidCount,
                _ => "Mid Exams",
                createdByUserId);
        }

        var hasLab = await CourseHasLabAsync(offeredCourseId);

        if (finalType != null)
        {
            await EnsureNumberedTemplatesAsync(
                offeredCourseId,
                finalType.AssessmentTypeId,
                GetRequiredFinalCount(hasLab),
                n => GetFinalTitle(n, hasLab),
                createdByUserId);
        }

        await NormalizeExamDefaultsAsync(
            offeredCourseId,
            midType?.AssessmentTypeId,
            finalType?.AssessmentTypeId,
            hasLab);
    }

    /// <summary>True when the course has lab credit hours.</summary>
    public async Task<bool> CourseHasLabAsync(int offeredCourseId)
    {
        var hours = await (
            from oc in _context.OfferedCourses.AsNoTracking()
            join course in _context.Courses.AsNoTracking() on oc.CourseId equals course.CourseId
            where oc.OfferedCourseId == offeredCourseId
            select course.LabCreditHours).FirstOrDefaultAsync();

        return (hours ?? 0) > 0;
    }

    /// <summary>
    /// Fixes the default titles and numbers of mid and final papers (e.g. "Mid Exams", "Final Theory"/"Final
    /// Lab").
    /// </summary>
    private async Task NormalizeExamDefaultsAsync(
        int offeredCourseId,
        int? midTypeId,
        int? finalTypeId,
        bool hasLab)
    {
        if (midTypeId != null)
        {
            var mids = await _context.Assessments
                .Where(a => a.OfferedCourseId == offeredCourseId && a.AssessmentTypeId == midTypeId)
                .ToListAsync();
            foreach (var assessment in mids)
            {
                assessment.Title = "Mid Exams";
                assessment.DueDate = null;
            }
        }

        if (finalTypeId != null)
        {
            var finals = await _context.Assessments
                .Where(a => a.OfferedCourseId == offeredCourseId && a.AssessmentTypeId == finalTypeId)
                .ToListAsync();
            foreach (var assessment in finals)
            {
                var no = assessment.AssessmentNo ?? 1;
                if (IsRequiredTemplate(AssessmentsControllerTypeNames.Final, no, hasLab))
                {
                    assessment.Title = GetFinalTitle(no, hasLab);
                }
                assessment.DueDate = null;
            }
        }

        if (midTypeId != null || finalTypeId != null)
        {
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>Adds missing numbered assessments of one type up to the required count.</summary>
    private async Task EnsureNumberedTemplatesAsync(
        int offeredCourseId,
        int assessmentTypeId,
        int requiredCount,
        Func<int, string> titleFactory,
        int createdByUserId)
    {
        var existingNos = await _context.Assessments
            .AsNoTracking()
            .Where(a =>
                a.OfferedCourseId == offeredCourseId &&
                a.AssessmentTypeId == assessmentTypeId &&
                a.AssessmentNo != null)
            .Select(a => a.AssessmentNo!.Value)
            .ToListAsync();

        var existingSet = existingNos.ToHashSet();
        var toAdd = new List<Assessment>();

        for (var n = 1; n <= requiredCount; n++)
        {
            if (existingSet.Contains(n))
            {
                continue;
            }

            toAdd.Add(new Assessment
            {
                OfferedCourseId = offeredCourseId,
                AssessmentTypeId = assessmentTypeId,
                AssessmentNo = n,
                Title = titleFactory(n),
                DueDate = null,
                TotalMarks = null,
                CreatedByUserId = createdByUserId,
                CreatedAt = DateTime.UtcNow
            });
        }

        if (toAdd.Count == 0)
        {
            return;
        }

        _context.Assessments.AddRange(toAdd);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Clears legacy seeded titles like "Assignment 1" / "Quiz 2" on still-empty templates
    /// so the UI can ask for a real name on first open.
    /// </summary>
    private async Task ClearLegacyNumberedTitlesAsync(
        int offeredCourseId,
        int assessmentTypeId,
        string typePrefix)
    {
        var candidates = await _context.Assessments
            .Include(a => a.AssessmentQuestions)
            .Where(a =>
                a.OfferedCourseId == offeredCourseId &&
                a.AssessmentTypeId == assessmentTypeId &&
                a.AssessmentNo != null &&
                a.AssessmentQuestions.Count == 0)
            .ToListAsync();

        var changed = false;
        foreach (var assessment in candidates)
        {
            var title = (assessment.Title ?? string.Empty).Trim();
            var no = assessment.AssessmentNo!.Value;
            if (IsLegacyNumberedTitle(title, typePrefix, no))
            {
                assessment.Title = string.Empty;
                changed = true;
            }
        }

        if (changed)
        {
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>True when a title is the old automatic form like "Quiz 3" (safe to rename).</summary>
    private static bool IsLegacyNumberedTitle(string title, string typePrefix, int assessmentNo)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        return string.Equals(title, $"{typePrefix} {assessmentNo}", StringComparison.OrdinalIgnoreCase)
            || string.Equals(title, $"{typePrefix}{assessmentNo}", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Writes (or replaces) the question paper files of every assessment of the course in the course folder.
    /// </summary>
    public async Task PublishQuestionPdfsForCourseAsync(int offeredCourseId, int teacherUserId)
    {
        var assessmentIds = await _context.Assessments
            .AsNoTracking()
            .Where(a => a.OfferedCourseId == offeredCourseId)
            .Select(a => a.AssessmentId)
            .ToListAsync();

        foreach (var assessmentId in assessmentIds)
        {
            await SyncQuestionPdfAsync(assessmentId, teacherUserId);
        }
    }

    /// <summary>
    /// Writes (or replaces) the question paper in master folder template g.
    /// Assignments and quizzes are Word briefs; mid/final exams use the BIIT exam layout PDF.
    /// </summary>
    public async Task SyncQuestionPdfAsync(int assessmentId, int teacherUserId)
    {
        var assessment = await _context.Assessments
            .AsNoTracking()
            .Include(a => a.AssessmentType)
            .Include(a => a.AssessmentQuestions)
                .ThenInclude(q => q.AssessmentQuestionClomappings)
                    .ThenInclude(m => m.Clo)
            .FirstOrDefaultAsync(a => a.AssessmentId == assessmentId);

        if (assessment == null || assessment.AssessmentQuestions.Count == 0)
        {
            return;
        }

        if (await HasTeacherUploadedQuestionPaperAsync(assessmentId))
        {
            return;
        }

        var typeName = assessment.AssessmentType?.AssessmentTypeName ?? AssessmentsControllerTypeNames.Assignment;
        var fileCategory = GetQuestionFileCategory(typeName);
        var isAssignment = string.Equals(
            typeName,
            AssessmentsControllerTypeNames.Assignment,
            StringComparison.OrdinalIgnoreCase);
        var isQuiz = string.Equals(
            typeName,
            AssessmentsControllerTypeNames.Quiz,
            StringComparison.OrdinalIgnoreCase);
        var isExam = string.Equals(typeName, AssessmentsControllerTypeNames.Mid, StringComparison.OrdinalIgnoreCase)
            || string.Equals(typeName, AssessmentsControllerTypeNames.Final, StringComparison.OrdinalIgnoreCase);
        var typePrefix = typeName switch
        {
            AssessmentsControllerTypeNames.Quiz => "Quiz",
            AssessmentsControllerTypeNames.Mid => "MidExam",
            AssessmentsControllerTypeNames.Final => "FinalExam",
            _ => "Assignment"
        };

        var assessmentNo = assessment.AssessmentNo ?? assessment.AssessmentId;
        var oc = await _context.OfferedCourses
            .AsNoTracking()
            .Include(x => x.Course)
            .Include(x => x.TeacherUser)
            .Include(x => x.Section)
                .ThenInclude(s => s.Session)
                    .ThenInclude(s => s.Program)
            .FirstOrDefaultAsync(x => x.OfferedCourseId == assessment.OfferedCourseId);
        var courseCode = oc?.Course.CourseCode ?? typePrefix;
        byte[] fileBytes;
        string safeFileName;
        if (isAssignment || isQuiz)
        {
            var kind = isQuiz ? "Quiz" : "Assignment";
            fileBytes = AssignmentWordGenerator.Generate(
                courseCode,
                assessmentNo,
                assessment.Title ?? string.Empty,
                assessment.DueDate,
                assessment.TotalMarks,
                BuildAssignmentQuestions(assessment),
                kind);
            safeFileName = AssignmentWordGenerator.FileName(courseCode, assessmentNo, kind);
        }
        else if (isExam)
        {
            var sessionTitle = oc?.Section?.Session?.SessionTitle ?? string.Empty;
            var examLabel = string.IsNullOrWhiteSpace(assessment.Title)
                ? typeName
                : assessment.Title.Trim();
            var sessionLine = string.IsNullOrWhiteSpace(sessionTitle)
                ? examLabel
                : $"{sessionTitle}: {examLabel}";
            fileBytes = ExamPaperWordGenerator.Generate(
                new ExamPaperWordGenerator.ExamHeader(
                    oc?.Course.CourseTitle ?? string.Empty,
                    courseCode,
                    sessionLine,
                    assessment.DueDate?.ToString("dd-MM-yyyy") ?? "________________",
                    "________________",
                    oc?.Section?.Session?.Program?.ProgramCode
                        ?? oc?.Section?.Session?.Program?.ProgramName
                        ?? string.Empty,
                    assessment.TotalMarks?.ToString("0.##") ?? "—",
                    oc?.TeacherUser?.FullName ?? string.Empty),
                BuildExamQuestions(assessment),
                ReadExamLogo("arid-logo.png"),
                ReadExamLogo("biit-logo.jpeg"));
            safeFileName = SanitizeExamFileName($"{courseCode} {examLabel} {sessionTitle}.docx");
        }
        else
        {
            var title = $"{typeName} {assessmentNo} - {assessment.Title}";
            fileBytes = BuildQuestionPaperPdf(assessment, title);
            safeFileName = $"{typePrefix}{assessmentNo}_Questions.pdf";
        }

        var bucket = AssessmentFolderLayout.ResolveBucket(typeName);
        var directory = await EnsureBucketDirectoryAsync(
            assessment.OfferedCourseId,
            teacherUserId,
            "g",
            bucket);

        var relativeFilePath = $"{directory.DirectoryPath}/{safeFileName}";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        // Remove prior question PDF links + CourseFolderFiles rows for this assessment.
        var priorLinks = await _context.AssessmentFiles
            .Where(af => af.AssessmentId == assessmentId && af.FilePurpose == PurposeQuestion)
            .ToListAsync();

        var priorFileIds = priorLinks.Select(l => l.FileId).Distinct().ToList();

        if (priorLinks.Count > 0)
        {
            _context.AssessmentFiles.RemoveRange(priorLinks);
            await _context.SaveChangesAsync();
        }

        foreach (var priorFileId in priorFileIds)
        {
            var pathCommand = new SqlCommand(
                "SELECT FilePath FROM CourseFolderFiles WHERE FileID = @FileID;",
                connection);
            pathCommand.Parameters.AddWithValue("@FileID", priorFileId);
            var priorPath = Convert.ToString(await pathCommand.ExecuteScalarAsync());
            if (!string.IsNullOrWhiteSpace(priorPath)
                && !string.Equals(priorPath, relativeFilePath, StringComparison.OrdinalIgnoreCase))
            {
                FolderStoragePath.DeleteExistingFiles(_environment, priorPath);
            }

            await DeleteCourseFolderFileAsync(connection, priorFileId);
        }

        // Replace any same-named file already in the directory (stale auto PDF/Word).
        await DeleteFilesByPathAsync(connection, relativeFilePath);

        var legacyPdf = $"{directory.DirectoryPath}/{typePrefix}{assessmentNo}_Questions.pdf";
        FolderStoragePath.DeleteExistingFiles(_environment, legacyPdf);
        await DeleteFilesByPathAsync(connection, legacyPdf);

        if (isExam)
        {
            var legacyExamPdf = Path.ChangeExtension(relativeFilePath, ".pdf");
            if (!string.Equals(legacyExamPdf, relativeFilePath, StringComparison.OrdinalIgnoreCase))
            {
                FolderStoragePath.DeleteExistingFiles(_environment, legacyExamPdf);
                await DeleteFilesByPathAsync(connection, legacyExamPdf);
            }
        }

        FolderStoragePath.WriteAllBytes(_environment, relativeFilePath, fileBytes);

        var insertFile = new SqlCommand(@"
            INSERT INTO CourseFolderFiles
            (
                DirectoryID,
                UploadedByUserID,
                FileName,
                FilePath,
                FileCategory,
                Remarks
            )
            OUTPUT INSERTED.FileID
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

        insertFile.Parameters.AddWithValue("@DirectoryID", directory.DirectoryId);
        insertFile.Parameters.AddWithValue("@UploadedByUserID", teacherUserId);
        insertFile.Parameters.AddWithValue("@FileName", safeFileName);
        insertFile.Parameters.AddWithValue("@FilePath", relativeFilePath);
        insertFile.Parameters.AddWithValue("@FileCategory", fileCategory);
        insertFile.Parameters.AddWithValue(
            "@Remarks",
            $"AssessmentID={assessmentId};Purpose={PurposeQuestion};{FolderAutoContentService.PublishedRemark}");

        var newFileId = Convert.ToInt32(await insertFile.ExecuteScalarAsync());

        _context.AssessmentFiles.Add(new AssessmentFile
        {
            AssessmentId = assessmentId,
            FileId = newFileId,
            FilePurpose = PurposeQuestion
        });

        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Turns an assessment's questions (and parts) into exam paper questions with CLO and marks.
    /// </summary>
    private static List<ExamPaperWordGenerator.ExamQuestion> BuildExamQuestions(Assessment assessment)
    {
        ExamPaperWordGenerator.ExamQuestion Map(AssessmentQuestion question)
        {
            var parts = assessment.AssessmentQuestions
                .Where(q => q.ParentQuestionId == question.QuestionId)
                .OrderBy(q => q.DisplayOrder ?? int.MaxValue)
                .ThenBy(q => q.QuestionNo)
                .ThenBy(q => q.QuestionId)
                .Select(Map)
                .ToList();

            var clo = FormatQuestionClos(question.AssessmentQuestionClomappings);
            if (string.IsNullOrWhiteSpace(clo) || clo == "—")
            {
                var rolled = parts
                    .Select(p => p.Clo)
                    .Where(c => !string.IsNullOrWhiteSpace(c) && c != "—")
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                clo = rolled.Count == 0 ? "—" : string.Join(", ", rolled);
            }

            var number = (question.QuestionNo ?? string.Empty).Trim();
            if (number.StartsWith("Q", StringComparison.OrdinalIgnoreCase))
            {
                number = number[1..].TrimStart('.', ')', ' ');
            }

            return new ExamPaperWordGenerator.ExamQuestion(
                string.IsNullOrWhiteSpace(number) ? "—" : number,
                question.QuestionText ?? string.Empty,
                clo,
                question.Marks?.ToString("0.##") ?? "—",
                parts);
        }

        return assessment.AssessmentQuestions
            .Where(q => q.ParentQuestionId == null)
            .OrderBy(q => q.DisplayOrder ?? int.MaxValue)
            .ThenBy(q => q.QuestionNo)
            .ThenBy(q => q.QuestionId)
            .Select(Map)
            .ToList();
    }

    /// <summary>
    /// Reads an exam logo image from wwwroot/exam-assets (or the project folder), or null.
    /// </summary>
    private byte[]? ReadExamLogo(string fileName)
    {
        var webRoot = string.IsNullOrWhiteSpace(_environment.WebRootPath)
            ? Path.Combine(_environment.ContentRootPath, "wwwroot")
            : _environment.WebRootPath;
        var candidates = new[]
        {
            Path.Combine(webRoot, "exam-assets", fileName),
            Path.Combine(_environment.ContentRootPath, "wwwroot", "exam-assets", fileName),
            Path.Combine(_environment.ContentRootPath, "exam-assets", fileName)
        };

        var path = candidates.FirstOrDefault(File.Exists);
        return path == null ? null : File.ReadAllBytes(path);
    }

    /// <summary>
    /// Makes an exam file name safe for disk (bad characters replaced, spaces collapsed).
    /// </summary>
    private static string SanitizeExamFileName(string fileName)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            fileName = fileName.Replace(invalid, '-');
        }

        fileName = string.Join(" ", fileName.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return string.IsNullOrWhiteSpace(fileName) ? "Exam.pdf" : fileName;
    }

    /// <summary>CLO codes of a question as text, e.g. "CLO1, CLO2".</summary>
    private static string FormatQuestionClos(IEnumerable<AssessmentQuestionClomapping> mappings)
    {
        var parts = (mappings ?? Array.Empty<AssessmentQuestionClomapping>())
            .Select(m =>
            {
                var code = m.Clo?.Clocode;
                if (string.IsNullOrWhiteSpace(code))
                {
                    return null;
                }

                return m.Percentage is > 0
                    ? $"{code} {m.Percentage.Value.ToString("0.##")}%"
                    : code;
            })
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();

        return parts.Count == 0 ? "—" : string.Join(", ", parts);
    }

    /// <summary>
    /// True when the teacher uploaded their own question paper (not one the system published), so it must not
    /// be overwritten.
    /// </summary>
    private async Task<bool> HasTeacherUploadedQuestionPaperAsync(int assessmentId)
    {
        var remarks = await (
            from link in _context.AssessmentFiles.AsNoTracking()
            join file in _context.CourseFolderFiles.AsNoTracking() on link.FileId equals file.FileId
            where link.AssessmentId == assessmentId && link.FilePurpose == PurposeQuestion
            select file.Remarks).ToListAsync();

        return remarks.Any(r =>
            !string.IsNullOrWhiteSpace(r)
            && r.IndexOf(FolderAutoContentService.PublishedRemark, StringComparison.OrdinalIgnoreCase) < 0);
    }

    /// <summary>Turns an assessment's questions (and parts) into assignment/quiz paper blocks.</summary>
    private static List<AssignmentWordGenerator.QuestionBlock> BuildAssignmentQuestions(Assessment assessment)
    {
        AssignmentWordGenerator.QuestionBlock Map(AssessmentQuestion question)
        {
            var parts = assessment.AssessmentQuestions
                .Where(q => q.ParentQuestionId == question.QuestionId)
                .OrderBy(q => q.DisplayOrder ?? int.MaxValue)
                .ThenBy(q => q.QuestionNo)
                .ThenBy(q => q.QuestionId)
                .Select(Map)
                .ToList();

            var clos = FormatQuestionClos(question.AssessmentQuestionClomappings);
            if (clos == "—")
            {
                clos = null;
            }

            if (string.IsNullOrWhiteSpace(clos) && parts.Count > 0)
            {
                var rolled = parts
                    .Select(p => p.Clos)
                    .Where(c => !string.IsNullOrWhiteSpace(c) && c != "—")
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                clos = rolled.Count == 0 ? null : string.Join(", ", rolled);
            }

            return new AssignmentWordGenerator.QuestionBlock(
                question.QuestionNo ?? string.Empty,
                question.QuestionText ?? string.Empty,
                question.Marks?.ToString("0.##"),
                clos,
                parts);
        }

        return assessment.AssessmentQuestions
            .Where(q => q.ParentQuestionId == null)
            .OrderBy(q => q.DisplayOrder ?? int.MaxValue)
            .ThenBy(q => q.QuestionNo)
            .ThenBy(q => q.QuestionId)
            .Select(Map)
            .ToList();
    }

    /// <summary>
    /// Builds a simple question paper PDF (title, number, due date, total marks and questions).
    /// </summary>
    private static byte[] BuildQuestionPaperPdf(Assessment assessment, string title)
    {
        var meta = new List<(string Label, string Value)>
        {
            ("Title", assessment.Title ?? "—"),
            ("Number", assessment.AssessmentNo?.ToString() ?? "—"),
            ("Due Date", assessment.DueDate?.ToString("yyyy-MM-dd") ?? "—"),
            ("Total Marks", assessment.TotalMarks?.ToString("0.##") ?? "—")
        };

        var questions = new List<(string Number, string Marks, string Clos, string Text)>();

        void AppendQuestions(IEnumerable<AssessmentQuestion> nodes, int level)
        {
            foreach (var question in nodes
                         .OrderBy(q => q.DisplayOrder ?? int.MaxValue)
                         .ThenBy(q => q.QuestionNo)
                         .ThenBy(q => q.QuestionId))
            {
                var cloParts = question.AssessmentQuestionClomappings
                    .Select(m =>
                    {
                        var code = m.Clo?.Clocode;
                        if (string.IsNullOrWhiteSpace(code))
                        {
                            return null;
                        }

                        return m.Percentage is > 0
                            ? $"{code} {m.Percentage:0.##}%"
                            : code;
                    })
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .OrderBy(c => c)
                    .ToList();

                var indent = level > 0 ? new string(' ', level * 2) : string.Empty;
                questions.Add((
                    $"{indent}{question.QuestionNo}",
                    question.Marks?.ToString("0.##") ?? "—",
                    cloParts.Count == 0 ? "—" : string.Join(", ", cloParts),
                    question.QuestionText ?? string.Empty));

                var children = assessment.AssessmentQuestions
                    .Where(q => q.ParentQuestionId == question.QuestionId)
                    .ToList();
                if (children.Count > 0)
                {
                    AppendQuestions(children, level + 1);
                }
            }
        }

        AppendQuestions(
            assessment.AssessmentQuestions.Where(q => q.ParentQuestionId == null),
            0);

        return StructuredPdfGenerator.GenerateQuestionPaper(title, meta, questions);
    }

    /// <summary>
    /// Makes sure a bucket folder (e.g. Quiz) exists inside a template folder and returns it.
    /// </summary>
    public async Task<(int DirectoryId, string DirectoryPath)> EnsureBucketDirectoryAsync(
        int offeredCourseId,
        int teacherUserId,
        string templateCode,
        string bucketName)
    {
        var parent = await EnsureTemplateDirectoryAsync(offeredCourseId, teacherUserId, templateCode);
        var safeBucket = AssessmentFolderLayout.BucketNames.FirstOrDefault(name =>
            string.Equals(name, bucketName, StringComparison.OrdinalIgnoreCase))
            ?? AssessmentFolderLayout.ResolveBucket(bucketName);

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return await EnsureChildDirectoryAsync(
            connection,
            parent.DirectoryId,
            parent.DirectoryPath,
            safeBucket);
    }

    /// <summary>
    /// Private staging under i-Samples for Best/Average/Worst originals.
    /// Hidden from submit-folder UI; only the merged pack is published to buckets.
    /// </summary>
    public async Task<(int DirectoryId, string DirectoryPath)> EnsureSampleStagingDirectoryAsync(
        int offeredCourseId,
        int teacherUserId)
    {
        var parent = await EnsureTemplateDirectoryAsync(offeredCourseId, teacherUserId, "i");
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return await EnsureChildDirectoryAsync(
            connection,
            parent.DirectoryId,
            parent.DirectoryPath,
            AssessmentFolderLayout.SampleStagingFolderName);
    }

    /// <summary>
    /// Makes sure all bucket folders exist inside an assessment template folder (g, h, i).
    /// </summary>
    public async Task EnsureAssessmentBucketsAsync(
        int offeredCourseId,
        int teacherUserId,
        string templateCode)
    {
        if (!AssessmentFolderLayout.IsAssessmentTemplate(templateCode))
        {
            return;
        }

        foreach (var bucket in AssessmentFolderLayout.BucketNames)
        {
            await EnsureBucketDirectoryAsync(offeredCourseId, teacherUserId, templateCode, bucket);
        }
    }

    /// <summary>
    /// Makes sure the template folder (e.g. g) exists in the course folder and returns it.
    /// </summary>
    private async Task<(int DirectoryId, string DirectoryPath)> EnsureTemplateDirectoryAsync(
        int offeredCourseId,
        int teacherUserId,
        string templateCode)
    {
        var folder = await EnsureCourseFolderAsync(offeredCourseId, teacherUserId);

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var templateCommand = new SqlCommand(@"
            SELECT TemplateItemID, TemplateCode, FolderItemName
            FROM CourseFolderTemplateItems
            WHERE TemplateCode = @TemplateCode;
        ", connection);
        templateCommand.Parameters.AddWithValue("@TemplateCode", templateCode);

        int templateItemId;
        string folderItemName;

        await using (var reader = await templateCommand.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException($"Folder template '{templateCode}' was not found.");
            }

            templateItemId = Convert.ToInt32(reader["TemplateItemID"]);
            folderItemName = Convert.ToString(reader["FolderItemName"]) ?? templateCode;
        }

        int parentId;
        string parentPath;

        var findDir = new SqlCommand(@"
            SELECT DirectoryID, DirectoryPath
            FROM CourseFolderDirectories
            WHERE CourseFolderID = @CourseFolderID
            AND TemplateItemID = @TemplateItemID
            AND ParentDirectoryID IS NULL;
        ", connection);
        findDir.Parameters.AddWithValue("@CourseFolderID", folder.CourseFolderId);
        findDir.Parameters.AddWithValue("@TemplateItemID", templateItemId);

        await using (var reader = await findDir.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                parentId = Convert.ToInt32(reader["DirectoryID"]);
                parentPath = Convert.ToString(reader["DirectoryPath"]) ?? string.Empty;
            }
            else
            {
                parentId = 0;
                parentPath = string.Empty;
            }
        }

        if (parentId == 0)
        {
            var directoryName = $"{templateCode}-{folderItemName}";
            var relativeDirectoryPath = $"{folder.RootFolderPath}/{directoryName}";
            Directory.CreateDirectory(GetAbsolutePath(relativeDirectoryPath));

            var insertDir = new SqlCommand(@"
                INSERT INTO CourseFolderDirectories
                (
                    CourseFolderID,
                    ParentDirectoryID,
                    TemplateItemID,
                    DirectoryName,
                    DirectoryPath
                )
                OUTPUT INSERTED.DirectoryID
                VALUES
                (
                    @CourseFolderID,
                    NULL,
                    @TemplateItemID,
                    @DirectoryName,
                    @DirectoryPath
                );
            ", connection);

            insertDir.Parameters.AddWithValue("@CourseFolderID", folder.CourseFolderId);
            insertDir.Parameters.AddWithValue("@TemplateItemID", templateItemId);
            insertDir.Parameters.AddWithValue("@DirectoryName", directoryName);
            insertDir.Parameters.AddWithValue("@DirectoryPath", relativeDirectoryPath);

            parentId = Convert.ToInt32(await insertDir.ExecuteScalarAsync());
            parentPath = relativeDirectoryPath;
        }

        if (AssessmentFolderLayout.IsAssessmentTemplate(templateCode))
        {
            foreach (var bucket in AssessmentFolderLayout.BucketNames)
            {
                await EnsureChildDirectoryAsync(connection, parentId, parentPath, bucket);
            }
        }

        return (parentId, parentPath);
    }

    /// <summary>Makes sure a child folder exists on disk and in the database and returns it.</summary>
    private async Task<(int DirectoryId, string DirectoryPath)> EnsureChildDirectoryAsync(
        SqlConnection connection,
        int parentDirectoryId,
        string parentDirectoryPath,
        string childName)
    {
        var findChild = new SqlCommand(@"
            SELECT DirectoryID, DirectoryPath
            FROM CourseFolderDirectories
            WHERE ParentDirectoryID = @ParentDirectoryID
            AND DirectoryName = @DirectoryName;
        ", connection);
        findChild.Parameters.AddWithValue("@ParentDirectoryID", parentDirectoryId);
        findChild.Parameters.AddWithValue("@DirectoryName", childName);

        await using (var reader = await findChild.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                var existingPath = Convert.ToString(reader["DirectoryPath"]) ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(existingPath))
                {
                    Directory.CreateDirectory(GetAbsolutePath(existingPath));
                }

                return (Convert.ToInt32(reader["DirectoryID"]), existingPath);
            }
        }

        var courseFolderIdCommand = new SqlCommand(@"
            SELECT CourseFolderID FROM CourseFolderDirectories WHERE DirectoryID = @DirectoryID;
        ", connection);
        courseFolderIdCommand.Parameters.AddWithValue("@DirectoryID", parentDirectoryId);
        var courseFolderId = Convert.ToInt32(await courseFolderIdCommand.ExecuteScalarAsync());

        var relativeDirectoryPath = $"{parentDirectoryPath.TrimEnd('/')}/{childName}";
        Directory.CreateDirectory(GetAbsolutePath(relativeDirectoryPath));

        var insertChild = new SqlCommand(@"
            INSERT INTO CourseFolderDirectories
            (
                CourseFolderID,
                ParentDirectoryID,
                TemplateItemID,
                DirectoryName,
                DirectoryPath
            )
            OUTPUT INSERTED.DirectoryID
            VALUES
            (
                @CourseFolderID,
                @ParentDirectoryID,
                NULL,
                @DirectoryName,
                @DirectoryPath
            );
        ", connection);
        insertChild.Parameters.AddWithValue("@CourseFolderID", courseFolderId);
        insertChild.Parameters.AddWithValue("@ParentDirectoryID", parentDirectoryId);
        insertChild.Parameters.AddWithValue("@DirectoryName", childName);
        insertChild.Parameters.AddWithValue("@DirectoryPath", relativeDirectoryPath);

        var childId = Convert.ToInt32(await insertChild.ExecuteScalarAsync());
        return (childId, relativeDirectoryPath);
    }

    /// <summary>
    /// Makes sure the course folder of the offered course exists and returns its id and root path.
    /// </summary>
    private async Task<(int CourseFolderId, string RootFolderPath)> EnsureCourseFolderAsync(
        int offeredCourseId,
        int teacherUserId)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var existing = new SqlCommand(@"
            SELECT CourseFolderID, RootFolderPath, FolderStatus
            FROM CourseFolders
            WHERE OfferedCourseID = @OfferedCourseID;
        ", connection);
        existing.Parameters.AddWithValue("@OfferedCourseID", offeredCourseId);

        await using (var reader = await existing.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                var status = Convert.ToString(reader["FolderStatus"]) ?? "";
                if (string.Equals(status, "Submitted", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Course folder is submitted and locked. Upload is not allowed.");
                }

                return (
                    Convert.ToInt32(reader["CourseFolderID"]),
                    Convert.ToString(reader["RootFolderPath"]) ?? string.Empty);
            }
        }

        var oc = await _context.OfferedCourses
            .Include(x => x.Course)
            .Include(x => x.Section)
            .Include(x => x.TeacherUser)
            .FirstOrDefaultAsync(x => x.OfferedCourseId == offeredCourseId)
            ?? throw new InvalidOperationException("Offered course not found.");

        var ownerFolderName =
            $"{SanitizeCompactName(oc.TeacherUser.FullName)}" +
            $"{SanitizeCompactName(oc.Course.CourseTitle)}" +
            $"{SanitizeCompactName(oc.Section.SectionName)}";

        var relativeRootPath = $"src/Folders/{ownerFolderName}/MasterFolder";
        Directory.CreateDirectory(GetAbsolutePath(relativeRootPath));

        var insert = new SqlCommand(@"
            INSERT INTO CourseFolders
            (
                OfferedCourseID,
                RootFolderName,
                RootFolderPath,
                CreatedByUserID,
                FolderStatus
            )
            OUTPUT INSERTED.CourseFolderID
            VALUES
            (
                @OfferedCourseID,
                @RootFolderName,
                @RootFolderPath,
                @CreatedByUserID,
                'Generated'
            );
        ", connection);

        insert.Parameters.AddWithValue("@OfferedCourseID", offeredCourseId);
        insert.Parameters.AddWithValue("@RootFolderName", ownerFolderName);
        insert.Parameters.AddWithValue("@RootFolderPath", relativeRootPath);
        insert.Parameters.AddWithValue("@CreatedByUserID", teacherUserId);

        var courseFolderId = Convert.ToInt32(await insert.ExecuteScalarAsync());
        return (courseFolderId, relativeRootPath);
    }

    /// <summary>Deletes a folder file row and its assessment links from the database.</summary>
    private static async Task DeleteCourseFolderFileAsync(SqlConnection connection, int fileId)
    {
        var delete = new SqlCommand(@"
            DELETE FROM AssessmentFiles WHERE FileID = @FileID;
            DELETE FROM CourseFolderFiles WHERE FileID = @FileID;
        ", connection);
        delete.Parameters.AddWithValue("@FileID", fileId);
        await delete.ExecuteNonQueryAsync();
    }

    /// <summary>Deletes all folder file rows (and assessment links) stored at a path.</summary>
    private static async Task DeleteFilesByPathAsync(SqlConnection connection, string relativeFilePath)
    {
        var delete = new SqlCommand(@"
            DELETE FROM AssessmentFiles
            WHERE FileID IN (SELECT FileID FROM CourseFolderFiles WHERE FilePath = @FilePath);

            DELETE FROM CourseFolderFiles WHERE FilePath = @FilePath;
        ", connection);
        delete.Parameters.AddWithValue("@FilePath", relativeFilePath);
        await delete.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Completed vs required count per assessment type of a course (for the teacher's course menu).
    /// </summary>
    public async Task<List<AssessmentTypeProgressDto>> GetAssessmentTypeProgressAsync(int offeredCourseId)
    {
        var hasLab = await CourseHasLabAsync(offeredCourseId);

        var assessments = await _context.Assessments
            .AsNoTracking()
            .Include(a => a.AssessmentType)
            .Include(a => a.AssessmentQuestions)
            .Where(a => a.OfferedCourseId == offeredCourseId)
            .ToListAsync();

        var assessmentIds = assessments.Select(a => a.AssessmentId).ToList();

        var markedAssessmentIds = (await _context.StudentAssessmentMarks
            .AsNoTracking()
            .Where(m => assessmentIds.Contains(m.AssessmentId))
            .Select(m => m.AssessmentId)
            .Distinct()
            .ToListAsync())
            .ToHashSet();

        var files = await _context.AssessmentFiles
            .AsNoTracking()
            .Include(f => f.File)
            .Where(f => assessmentIds.Contains(f.AssessmentId))
            .ToListAsync();

        var typeNames = new[]
        {
            AssessmentsControllerTypeNames.Assignment,
            AssessmentsControllerTypeNames.Quiz,
            AssessmentsControllerTypeNames.Mid,
            AssessmentsControllerTypeNames.Final
        };

        var result = new List<AssessmentTypeProgressDto>();

        foreach (var typeName in typeNames)
        {
            var typeAssessments = assessments
                .Where(a => string.Equals(a.AssessmentType?.AssessmentTypeName, typeName, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var totalTemplates = typeAssessments.Count;
            if (totalTemplates == 0)
            {
                totalTemplates = GetRequiredTemplateCount(typeName, hasLab);
            }

            var completedCount = 0;
            foreach (var a in typeAssessments)
            {
                var questionCount = a.AssessmentQuestions.Count(q => q.ParentQuestionId == null);
                if (questionCount == 0 || !a.IsSetupComplete)
                {
                    continue;
                }

                var hasMarks = markedAssessmentIds.Contains(a.AssessmentId);
                if (!hasMarks)
                {
                    continue;
                }

                var aFiles = files.Where(f => f.AssessmentId == a.AssessmentId).ToList();
                var hasSolution = aFiles.Any(f =>
                    string.Equals(f.FilePurpose, "Solution", StringComparison.OrdinalIgnoreCase)
                    || (f.File?.FileCategory != null && f.File.FileCategory.Contains("Solution", StringComparison.OrdinalIgnoreCase)));

                var hasSamples = aFiles.Any(f =>
                    string.Equals(f.FilePurpose, "Best Sample", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(f.FilePurpose, "Average Sample", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(f.FilePurpose, "Worst Sample", StringComparison.OrdinalIgnoreCase)
                    || (f.FilePurpose != null && f.FilePurpose.Contains("Sample", StringComparison.OrdinalIgnoreCase))
                    || (f.File?.FileCategory != null && f.File.FileCategory.Contains("Sample", StringComparison.OrdinalIgnoreCase)));

                if (hasSolution && hasSamples)
                {
                    completedCount++;
                }
            }

            result.Add(new AssessmentTypeProgressDto
            {
                TypeName = typeName,
                CompletedCount = completedCount,
                TotalCount = totalTemplates
            });
        }

        return result;
    }

    /// <summary>Full disk path of a stored relative path.</summary>
    private string GetAbsolutePath(string relativePath)
        => FolderStoragePath.Resolve(_environment, relativePath);

    /// <summary>Keeps only letters and digits (bad file name characters removed first).</summary>
    private static string SanitizeCompactName(string value)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            value = value.Replace(invalid, '-');
        }

        return new string(value.Where(char.IsLetterOrDigit).ToArray());
    }
}

/// <summary>Avoid circular type refs to AssessmentsController constants.</summary>
internal static class AssessmentsControllerTypeNames
{
    public const string Assignment = "Assignment";
    public const string Quiz = "Quiz";
    public const string Mid = "Mid";
    public const string Final = "Final";
}
