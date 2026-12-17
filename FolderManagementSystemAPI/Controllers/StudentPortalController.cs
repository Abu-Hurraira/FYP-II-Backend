using System.Security.Claims;
using FolderManagementSystemAPI.Models;
using WebApplication1.Models.TeacherScaffold;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>
/// Student portal (read-only, own data only). The student is always taken from the login
/// token — never from the request — so one student can never read another student's data.
/// </summary>
[Route("api/[controller]")]
[ApiController]
[Authorize(Roles = StudentAccountService.RoleName)]
public class StudentPortalController : ControllerBase
{
    private static readonly string[] PaperTypes =
    {
        AssessmentsControllerTypeNames.Assignment,
        AssessmentsControllerTypeNames.Quiz,
        AssessmentsControllerTypeNames.Mid,
        AssessmentsControllerTypeNames.Final
    };

    private readonly FolderManagementDbContext _context;
    private readonly CloAttainmentService _attainment;
    private readonly CourseResultService _courseResults;
    private readonly IWebHostEnvironment _environment;

    /// <summary>
    /// Receives the database context, CLO attainment and course result services, and the environment.
    /// </summary>
    public StudentPortalController(
        FolderManagementDbContext context,
        CloAttainmentService attainment,
        CourseResultService courseResults,
        IWebHostEnvironment environment)
    {
        _context = context;
        _attainment = attainment;
        _courseResults = courseResults;
        _environment = environment;
    }

    /// <summary>
    /// The logged-in student: their login user and all their Students rows (one per program).
    /// </summary>
    private sealed record StudentContext(User Login, List<Student> Records)
    {
        public List<int> StudentIds => Records.Select(r => r.StudentId).ToList();
    }

    /// <summary>The signed-in student's login and every Students row with the same ARID number.</summary>
    private async Task<StudentContext?> GetStudentAsync()
    {
        var claim = User.FindFirstValue(JwtTokenService.UserIdClaim) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claim, out var userId))
        {
            return null;
        }

        var login = await _context.Users.FirstOrDefaultAsync(u => u.UserId == userId);
        if (login?.AridNo == null)
        {
            return null;
        }

        var key = StudentAccountService.NormalizeArid(login.AridNo);
        var records = await _context.Students
            .AsNoTracking()
            .Include(s => s.Section).ThenInclude(sec => sec.Session).ThenInclude(sess => sess.Program)
            .Where(s => s.AridNo.ToLower() == key)
            .ToListAsync();

        // An ARID number belongs to one person. If the same ARID was entered for different
        // people by mistake, keep only the records with this login's name so data never mixes.
        var sameName = records
            .Where(r => string.Equals(r.FullName.Trim(), login.FullName.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (sameName.Count > 0)
        {
            records = sameName;
        }

        return records.Count == 0 ? null : new StudentContext(login, records);
    }

    /// <summary>Offered courses of the student: explicit enrolments plus every course of their sections.</summary>
    private async Task<List<int>> GetCourseIdsAsync(StudentContext student)
    {
        var ids = student.StudentIds;
        var sectionIds = student.Records.Select(r => r.SectionId).Distinct().ToList();
        var enrolled = await _context.StudentOfferedCourses.AsNoTracking()
            .Where(soc => ids.Contains(soc.StudentId))
            .Select(soc => soc.OfferedCourseId)
            .ToListAsync();
        var bySection = await _context.OfferedCourses.AsNoTracking()
            .Where(oc => sectionIds.Contains(oc.SectionId))
            .Select(oc => oc.OfferedCourseId)
            .ToListAsync();
        return enrolled.Union(bySection).Distinct().ToList();
    }

    /// <summary>The Students row used for a course (the one in that course's program).</summary>
    private static Student? RecordForProgram(StudentContext student, int programId) =>
        student.Records.FirstOrDefault(r => r.Section?.Session?.ProgramId == programId) ?? student.Records.FirstOrDefault();

    /// <summary>
    /// Checks the logged-in student is enrolled in the course; returns the student, the course scope or an
    /// error.
    /// </summary>
    private async Task<(StudentContext? Student, CloAttainmentService.OfferedCourseScope? Scope, ActionResult? Error)> ResolveCourseAsync(int offeredCourseId)
    {
        var student = await GetStudentAsync();
        if (student == null)
        {
            return (null, null, Forbid());
        }

        var courseIds = await GetCourseIdsAsync(student);
        if (!courseIds.Contains(offeredCourseId))
        {
            return (student, null, NotFound(new { message = "This course is not one of your courses." }));
        }

        var scope = await _attainment.GetScopeForReadAsync(offeredCourseId);
        return scope == null
            ? (student, null, NotFound(new { message = "Course not found." }))
            : (student, scope, null);
    }

    /// <summary>
    /// Assignment papers are visible once uploaded. Quiz, Mid and Final papers are visible only
    /// from their date onward (or once the student has marks), so a paper never leaks early.
    /// </summary>
    private static (bool Visible, string? AvailableFrom) PaperVisibility(Assessment assessment, bool hasMarks)
    {
        var type = assessment.AssessmentType?.AssessmentTypeName ?? string.Empty;
        if (string.Equals(type, AssessmentsControllerTypeNames.Assignment, StringComparison.OrdinalIgnoreCase) || hasMarks)
        {
            return (true, null);
        }

        if (assessment.DueDate == null)
        {
            return (false, null);
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        return assessment.DueDate.Value <= today
            ? (true, null)
            : (false, assessment.DueDate.Value.ToString("yyyy-MM-dd"));
    }

    /// <summary>GET me: the student's profile and enrolled courses.</summary>
    [HttpGet("me")]
    public async Task<IActionResult> GetMe()
    {
        var student = await GetStudentAsync();
        if (student == null)
        {
            return NotFound(new { message = "No student record is linked to this login." });
        }

        var courseIds = await GetCourseIdsAsync(student);
        var courses = await (
            from oc in _context.OfferedCourses.AsNoTracking()
            join course in _context.Courses on oc.CourseId equals course.CourseId
            join section in _context.Sections on oc.SectionId equals section.SectionId
            join session in _context.AcademicSessions on section.SessionId equals session.SessionId
            where courseIds.Contains(oc.OfferedCourseId)
            orderby course.CourseCode
            select new
            {
                oc.OfferedCourseId,
                CourseCode = course.CourseCode ?? string.Empty,
                course.CourseTitle,
                section.SectionName,
                session.SessionTitle,
                session.ProgramId,
                ProgramCode = session.Program != null ? session.Program.ProgramCode : null,
                TeacherName = oc.TeacherUser != null ? oc.TeacherUser.FullName : string.Empty,
                CreditHours = (course.ClassCreditHours ?? 0) + (course.LabCreditHours ?? 0)
            }).ToListAsync();

        // Grade of each course whose result the teacher has generated (same rule as the Result page).
        var ids = student.StudentIds;
        var results = (await _context.StudentCourseResults.AsNoTracking()
                .Where(r => ids.Contains(r.StudentId) && courseIds.Contains(r.OfferedCourseId))
                .Select(r => new { r.OfferedCourseId, r.Percentage })
                .ToListAsync())
            .GroupBy(r => r.OfferedCourseId)
            .ToDictionary(g => g.Key, g => g.First().Percentage);
        var coursesWithGrades = courses.Select(c =>
        {
            string? grade = null;
            decimal? percentage = null;
            if (results.TryGetValue(c.OfferedCourseId, out var pct))
            {
                percentage = pct;
                grade = CourseResultService.CalculateGradeAndQPoint(pct, c.CreditHours).Grade;
            }

            return new
            {
                c.OfferedCourseId,
                c.CourseCode,
                c.CourseTitle,
                c.SectionName,
                c.SessionTitle,
                c.ProgramId,
                c.ProgramCode,
                c.TeacherName,
                c.CreditHours,
                Grade = grade,
                Percentage = percentage,
                // D or F means the student did not pass this course.
                IsFailing = grade is "D" or "F"
            };
        }).ToList();

        var first = student.Records[0];
        var programs = student.Records
            .Where(r => r.Section?.Session?.Program != null)
            .Select(r => r.Section.Session.Program!)
            .GroupBy(p => p.ProgramId)
            .Select(g => new { g.Key, g.First().ProgramCode, g.First().ProgramName })
            .Select(p => new { ProgramId = p.Key, p.ProgramCode, p.ProgramName })
            .ToList();

        return Ok(new
        {
            first.FullName,
            first.AridNo,
            first.Email,
            Sections = student.Records.Select(r => r.Section?.SectionName).Where(n => n != null).Distinct().ToList(),
            Programs = programs,
            Courses = coursesWithGrades
        });
    }

    /// <summary>Question papers of the course (Assignment, Quiz, Mid, Final). Papers only — no solutions or samples.</summary>
    [HttpGet("courses/{offeredCourseId:int}/papers")]
    public async Task<IActionResult> GetPapers(int offeredCourseId)
    {
        var (student, scope, error) = await ResolveCourseAsync(offeredCourseId);
        if (error != null) return error;

        var assessments = await _context.Assessments.AsNoTracking()
            .Include(a => a.AssessmentType)
            .Where(a => a.OfferedCourseId == offeredCourseId && PaperTypes.Contains(a.AssessmentType.AssessmentTypeName))
            .ToListAsync();
        var assessmentIds = assessments.Select(a => a.AssessmentId).ToList();
        var ids = student!.StudentIds;

        var papers = await (
            from link in _context.AssessmentFiles.AsNoTracking()
            join file in _context.CourseFolderFiles.AsNoTracking() on link.FileId equals file.FileId
            where assessmentIds.Contains(link.AssessmentId) && link.FilePurpose == AssessmentFolderSyncService.PurposeQuestion
            select new { link.AssessmentId, file.FileId, file.FileName, file.UploadedAt }).ToListAsync();
        var marked = (await _context.StudentAssessmentMarks.AsNoTracking()
                .Where(m => assessmentIds.Contains(m.AssessmentId) && ids.Contains(m.StudentId))
                .Select(m => m.AssessmentId)
                .ToListAsync())
            .ToHashSet();

        var items = assessments
            .Select(a =>
            {
                var paper = papers.Where(p => p.AssessmentId == a.AssessmentId).OrderByDescending(p => p.UploadedAt).FirstOrDefault();
                if (paper == null) return null;
                var (visible, availableFrom) = PaperVisibility(a, marked.Contains(a.AssessmentId));
                return new
                {
                    a.AssessmentId,
                    Type = a.AssessmentType.AssessmentTypeName,
                    a.AssessmentNo,
                    a.Title,
                    DueDate = a.DueDate?.ToString("yyyy-MM-dd"),
                    a.TotalMarks,
                    Visible = visible,
                    AvailableFrom = availableFrom,
                    FileId = visible ? paper.FileId : (int?)null,
                    FileName = visible ? paper.FileName : null
                };
            })
            .Where(x => x != null)
            .OrderBy(x => Array.IndexOf(PaperTypes, x!.Type))
            .ThenBy(x => x!.AssessmentNo ?? int.MaxValue)
            .ToList();

        return Ok(new { scope!.CourseCode, scope.CourseTitle, scope.SectionName, Papers = items });
    }

    /// <summary>
    /// GET papers/{fileId}/download: downloads a question paper once it is available to students.
    /// </summary>
    [HttpGet("papers/{fileId:int}/download")]
    public async Task<IActionResult> DownloadPaper(int fileId)
    {
        var student = await GetStudentAsync();
        if (student == null) return Forbid();

        var link = await _context.AssessmentFiles.AsNoTracking()
            .Include(l => l.Assessment).ThenInclude(a => a.AssessmentType)
            .Include(l => l.File)
            .FirstOrDefaultAsync(l => l.FileId == fileId && l.FilePurpose == AssessmentFolderSyncService.PurposeQuestion);
        if (link == null || !PaperTypes.Contains(link.Assessment.AssessmentType.AssessmentTypeName))
        {
            return NotFound(new { message = "Question paper not found." });
        }

        var courseIds = await GetCourseIdsAsync(student);
        if (!courseIds.Contains(link.Assessment.OfferedCourseId))
        {
            return NotFound(new { message = "Question paper not found." });
        }

        var ids = student.StudentIds;
        var hasMarks = await _context.StudentAssessmentMarks.AnyAsync(m => m.AssessmentId == link.AssessmentId && ids.Contains(m.StudentId));
        if (!PaperVisibility(link.Assessment, hasMarks).Visible)
        {
            return BadRequest(new { message = "This paper is not available yet." });
        }

        var absolute = FolderStoragePath.ResolveExistingFile(_environment, link.File.FilePath);
        if (string.IsNullOrWhiteSpace(absolute) || !System.IO.File.Exists(absolute))
        {
            return NotFound(new { message = "The paper file was not found on the server." });
        }

        var bytes = await System.IO.File.ReadAllBytesAsync(absolute);
        var extension = Path.GetExtension(link.File.FileName ?? string.Empty).ToLowerInvariant();
        var contentType = extension switch
        {
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => "application/octet-stream"
        };
        return File(bytes, contentType, link.File.FileName);
    }

    /// <summary>The student's own marks: per assessment (with per-question marks) and the component marks the teacher entered.</summary>
    [HttpGet("courses/{offeredCourseId:int}/marks")]
    public async Task<IActionResult> GetMarks(int offeredCourseId)
    {
        var (student, scope, error) = await ResolveCourseAsync(offeredCourseId);
        if (error != null) return error;
        var record = RecordForProgram(student!, scope!.ProgramId)!;
        var ids = student!.StudentIds;

        var assessments = await _context.Assessments.AsNoTracking()
            .Include(a => a.AssessmentType)
            .Include(a => a.AssessmentQuestions)
            .Where(a => a.OfferedCourseId == offeredCourseId)
            .ToListAsync();
        var assessmentIds = assessments.Select(a => a.AssessmentId).ToList();
        var totals = (await _context.StudentAssessmentMarks.AsNoTracking()
                .Where(m => assessmentIds.Contains(m.AssessmentId) && ids.Contains(m.StudentId))
                .ToListAsync())
            .GroupBy(m => m.AssessmentId)
            .ToDictionary(g => g.Key, g => g.First().ObtainedMarks);
        var questionIds = assessments.SelectMany(a => a.AssessmentQuestions).Select(q => q.QuestionId).ToList();
        var questionMarks = (await _context.StudentQuestionMarks.AsNoTracking()
                .Where(m => questionIds.Contains(m.QuestionId) && ids.Contains(m.StudentId))
                .ToListAsync())
            .GroupBy(m => m.QuestionId)
            .ToDictionary(g => g.Key, g => g.First().ObtainedMarks);

        // Only assessments the teacher has marked for this student.
        var assessmentMarks = assessments
            .Where(a => totals.ContainsKey(a.AssessmentId))
            .OrderBy(a => Array.IndexOf(PaperTypes, a.AssessmentType.AssessmentTypeName) is var i && i < 0 ? 99 : i)
            .ThenBy(a => a.AssessmentNo ?? int.MaxValue)
            .Select(a => new
            {
                a.AssessmentId,
                Type = a.AssessmentType.AssessmentTypeName,
                a.AssessmentNo,
                a.Title,
                a.TotalMarks,
                Obtained = totals[a.AssessmentId],
                Questions = a.AssessmentQuestions
                    .Where(q => !a.AssessmentQuestions.Any(c => c.ParentQuestionId == q.QuestionId))
                    .OrderBy(q => q.DisplayOrder ?? int.MaxValue)
                    .ThenBy(q => q.QuestionId)
                    .Select(q => new
                    {
                        q.QuestionNo,
                        q.Marks,
                        Obtained = questionMarks.TryGetValue(q.QuestionId, out var got) ? got : (decimal?)null
                    })
                    .ToList()
            })
            .ToList();

        // Component marks (attendance, lab tasks, project, extra items) — only values the teacher entered.
        var sheet = await _courseResults.GetComponentMarksSheetAsync(scope);
        var row = sheet.Students.FirstOrDefault(s => ids.Contains(s.StudentId));
        var components = new List<object>();
        if (row != null)
        {
            if (sheet.ShowAttendance && row.AttendancePercent.HasValue)
                components.Add(new { Label = "Attendance", Obtained = row.AttendancePercent, Max = (decimal?)100, Unit = "%" });
            if (sheet.ShowLabTasks && row.LabTaskObtained.HasValue)
                components.Add(new { Label = "Lab tasks", Obtained = row.LabTaskObtained, Max = (decimal?)sheet.LabTaskMax, Unit = "" });
            if (sheet.ShowProject && row.ProjectObtained.HasValue)
                components.Add(new { Label = "Project", Obtained = row.ProjectObtained, Max = (decimal?)sheet.ProjectMax, Unit = "" });
            foreach (var column in sheet.ExtraColumns)
            {
                if (row.ExtraObtained.TryGetValue(column.Key, out var value) && value.HasValue)
                    components.Add(new { column.Label, Obtained = value, Max = (decimal?)column.MaxMarks, Unit = "" });
            }
        }

        return Ok(new
        {
            scope.CourseCode,
            scope.CourseTitle,
            scope.SectionName,
            Student = new { record.FullName, record.AridNo },
            Assessments = assessmentMarks,
            Components = components
        });
    }

    /// <summary>The student's own course result (only once the teacher has generated results).</summary>
    [HttpGet("courses/{offeredCourseId:int}/result")]
    public async Task<IActionResult> GetResult(int offeredCourseId)
    {
        var (student, scope, error) = await ResolveCourseAsync(offeredCourseId);
        if (error != null) return error;

        var grid = await _courseResults.GetResultsAsync(scope!);
        var row = grid.Students.FirstOrDefault(s => student!.StudentIds.Contains(s.StudentId));
        return Ok(new
        {
            grid.CourseCode,
            grid.CourseTitle,
            grid.SectionName,
            grid.TeacherName,
            grid.SessionTitle,
            grid.CreditHoursDisplay,
            grid.GeneratedAt,
            Scheme = new
            {
                grid.Scheme.HomeworkMarks,
                grid.Scheme.MidMarks,
                grid.Scheme.LabMarks,
                grid.Scheme.FinalMarks,
                grid.Scheme.TotalMarks,
                grid.Scheme.HasLab
            },
            Result = row == null
                ? null
                : new
                {
                    row.HomeworkMarks,
                    row.MidMarks,
                    row.LabMarks,
                    row.FinalMarks,
                    row.TotalObtained,
                    row.TotalMax,
                    row.Percentage,
                    row.Grade,
                    row.QPoint
                }
        });
    }

    /// <summary>The student's PLO attainment in this course only (same numbers as the course PLO results).</summary>
    [HttpGet("courses/{offeredCourseId:int}/plo")]
    public async Task<IActionResult> GetCoursePlo(int offeredCourseId)
    {
        var (student, scope, error) = await ResolveCourseAsync(offeredCourseId);
        if (error != null) return error;
        return Ok(await _attainment.GetStudentCoursePloAsync(scope!, student!.StudentIds));
    }

    /// <summary>The same PLO matrix the HOD sees, for this student only.</summary>
    [HttpGet("plo-matrix")]
    public async Task<IActionResult> GetPloMatrix([FromQuery] int? programId = null)
    {
        var student = await GetStudentAsync();
        if (student == null) return Forbid();

        var record = programId is > 0
            ? student.Records.FirstOrDefault(r => r.Section?.Session?.ProgramId == programId)
            : student.Records.FirstOrDefault();
        var effectiveProgramId = record?.Section?.Session?.ProgramId;
        if (record == null || effectiveProgramId == null)
        {
            return NotFound(new { message = "You are not enrolled in this program." });
        }

        var matrix = await _attainment.GetStudentPloMatrixAsync(effectiveProgramId.Value, record.StudentId);
        return matrix == null ? NotFound(new { message = "No PLO results found." }) : Ok(matrix);
    }

    /// <summary>Request body for change-password: current and new password.</summary>
    public sealed class ChangePasswordDto
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    /// <summary>
    /// POST change-password: student changes their password (new one at least 6 characters).
    /// </summary>
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
    {
        var student = await GetStudentAsync();
        if (student == null) return Forbid();

        if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 6)
        {
            return BadRequest(new { message = "The new password must be at least 6 characters." });
        }

        var hasher = new PasswordHasher<User>();
        var login = await _context.Users.FirstAsync(u => u.UserId == student.Login.UserId);
        if (hasher.VerifyHashedPassword(login, login.PasswordHash, dto.CurrentPassword ?? string.Empty) == PasswordVerificationResult.Failed)
        {
            return BadRequest(new { message = "Your current password is not correct." });
        }

        login.PasswordHash = hasher.HashPassword(login, dto.NewPassword);
        await _context.SaveChangesAsync();
        return Ok(new { message = "Password changed." });
    }
}
