// API for the HOD to allocate upload tasks per section (CLOs, CLO-PLO, CLO-Task, Mid, Final, folder template)
// and to check a section's task checklist.
using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Models;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Endpoints under api/HodUploadAllocation.</summary>
[Route("api/[controller]")]
[ApiController]
public class HodUploadAllocationController : ControllerBase
{
    private readonly FolderManagementDbContext _context;
    private readonly TeacherPermissionService _permissionService;
    private readonly ContentSubmissionService _contentSubmissionService;
    private readonly CourseResultService _courseResults;
    private readonly HodProgramService _hodPrograms;

    /// <summary>
    /// Receives the database context and the permission and content submission services.
    /// </summary>
    public HodUploadAllocationController(
        FolderManagementDbContext context,
        TeacherPermissionService permissionService,
        ContentSubmissionService contentSubmissionService,
        CourseResultService courseResults,
        HodProgramService hodPrograms)
    {
        _hodPrograms = hodPrograms;
        _context = context;
        _permissionService = permissionService;
        _contentSubmissionService = contentSubmissionService;
        _courseResults = courseResults;
    }

    /// <summary>
    /// Every task/event of one offered course (section) with whether it is complete:
    /// the HOD-allocated tasks for this course, then the section's own course work.
    /// </summary>
    [HttpGet("offered-course/{offeredCourseId:int}/checklist")]
    public async Task<IActionResult> GetCourseChecklist(int offeredCourseId, [FromQuery] int teacherUserId)
    {
        var offering = await (
            from oc in _context.OfferedCourses.AsNoTracking()
            join course in _context.Courses.AsNoTracking() on oc.CourseId equals course.CourseId
            join section in _context.Sections.AsNoTracking() on oc.SectionId equals section.SectionId
            join session in _context.AcademicSessions.AsNoTracking() on section.SessionId equals session.SessionId
            where oc.OfferedCourseId == offeredCourseId
            select new { oc.OfferedCourseId, oc.CourseId, oc.TeacherUserId, course.CourseTitle, course.CourseCode, section.SectionName, section.SessionId, session.ProgramId })
            .FirstOrDefaultAsync();
        if (offering == null)
        {
            return NotFound(new { message = "Offered course not found." });
        }

        var groups = new List<object>();
        static object Item(string key, string label, bool done, string detail) => new { key, label, done, detail };

        // 1) Tasks the HOD allocated for this course (same rules as the View Tasks page).
        var programCourseId = await _permissionService.EnsureProgramCourseAsync(offering.ProgramId, offering.CourseId);
        HodUploadAllocationFlagsDto flags;
        if (await _context.HodUploadAllocations.AsNoTracking().AnyAsync())
        {
            var saved = await _context.HodUploadAllocations.AsNoTracking().FirstOrDefaultAsync(x => x.OfferedCourseId == offeredCourseId);
            flags = saved != null ? MapSaved(saved) : new HodUploadAllocationFlagsDto();
        }
        else
        {
            var tf = await _permissionService.GetTeacherFlagsForOfferedCourseAsync(teacherUserId, offeredCourseId);
            flags = new HodUploadAllocationFlagsDto
            {
                Clos = tf.CanManageClos, CloPloMapping = tf.CanManageCloPloMapping, CloTaskMapping = tf.CanManageCloTaskMapping,
                Mid = tf.CanUploadMidExamQuestions, Final = tf.CanUploadFinalExamQuestions, FolderTemplate = tf.CanUploadWeeklyContent
            };
        }

        var hodItems = new List<object>();
        if (flags.Clos || flags.CloPloMapping || flags.CloTaskMapping)
        {
            var closDone =
                await _contentSubmissionService.HasApprovedClosAsync(programCourseId, offering.SessionId) &&
                await _contentSubmissionService.HasApprovedMappingAsync(programCourseId, offering.SessionId, ContentSubmissionTypeCodes.CloPloMapping) &&
                await _contentSubmissionService.HasApprovedMappingAsync(programCourseId, offering.SessionId, ContentSubmissionTypeCodes.CloTaskMapping);
            hodItems.Add(Item("hod-clos", "CLOs, CLO-PLO map and Task-CLO map", closDone, closDone ? "Approved by HOD" : "Not approved yet"));
        }
        if (flags.Mid)
        {
            var st = await _contentSubmissionService.GetExamReviewStatusAsync(programCourseId, offering.SessionId, ContentSubmissionTypeCodes.MidExam);
            hodItems.Add(Item("hod-mid", "Mid term exam paper", st == ContentStatuses.Approved, string.IsNullOrWhiteSpace(st) ? "Not submitted" : st));
        }
        if (flags.Final)
        {
            var st = await _contentSubmissionService.GetExamReviewStatusAsync(programCourseId, offering.SessionId, ContentSubmissionTypeCodes.FinalExam);
            hodItems.Add(Item("hod-final", "Final term exam paper", st == ContentStatuses.Approved, string.IsNullOrWhiteSpace(st) ? "Not submitted" : st));
        }
        if (flags.FolderTemplate)
        {
            var done = await _contentSubmissionService.HasCurrentApprovedSubmissionAsync(programCourseId, offering.SessionId, ContentSubmissionTypeCodes.WeeklyContent);
            hodItems.Add(Item("hod-weekly", "Weekly content / folder contents", done, done ? "Approved by HOD" : "Not approved yet"));
        }
        if (hodItems.Count > 0)
        {
            groups.Add(new { title = "Allocated by HOD", items = hodItems });
        }

        // 2) This section's course work.
        var work = new List<object>();
        var topicTotal = await _context.OfferedCourseTopicProgresses.CountAsync(t => t.OfferedCourseId == offeredCourseId);
        var topicDone = await _context.OfferedCourseTopicProgresses.CountAsync(t => t.OfferedCourseId == offeredCourseId && t.IsCompleted);
        work.Add(Item("weekly", "Weekly topics covered", topicTotal > 0 && topicDone == topicTotal,
            topicTotal == 0 ? "No weekly content loaded" : $"{topicDone} of {topicTotal} topics"));

        var studentIds = await _context.StudentOfferedCourses.AsNoTracking().Where(s => s.OfferedCourseId == offeredCourseId).Select(s => s.StudentId).ToListAsync();
        work.Add(Item("students", "Students enrolled", studentIds.Count > 0, $"{studentIds.Count} students"));

        var lectures = await _context.AttendanceRecords.AsNoTracking().Where(r => r.OfferedCourseId == offeredCourseId)
            .Select(r => r.AttendanceDate).Distinct().CountAsync();
        work.Add(Item("attendance", "Attendance marked", lectures > 0, lectures == 0 ? "No lectures recorded" : $"{lectures} lectures recorded"));

        var scope = new CloAttainmentService.OfferedCourseScope { OfferedCourseId = offeredCourseId };
        var readiness = await _courseResults.GetReadinessAsync(scope);
        var assessments = await _context.Assessments.AsNoTracking().Include(a => a.AssessmentType)
            .Where(a => a.OfferedCourseId == offeredCourseId).ToListAsync();
        var markedPairs = await (
            from m in _context.StudentAssessmentMarks.AsNoTracking()
            join a in _context.Assessments.AsNoTracking() on m.AssessmentId equals a.AssessmentId
            where a.OfferedCourseId == offeredCourseId
            select new { m.AssessmentId, m.StudentId }).ToListAsync();
        var markedCount = markedPairs.GroupBy(p => p.AssessmentId).ToDictionary(g => g.Key, g => g.Select(x => x.StudentId).Distinct().Count());
        var labels = new Dictionary<string, string> { ["Assignment"] = "Assignments", ["Quiz"] = "Quizzes", ["Mid"] = "Mid exam", ["Final"] = "Final exam" };
        foreach (var g in readiness.RequiredGroups)
        {
            var name = labels.TryGetValue(g.AssessmentTypeName, out var l) ? l : g.AssessmentTypeName;
            work.Add(Item($"setup-{g.AssessmentTypeName}", $"{name}: papers set up", g.IsComplete, $"{g.CompletedCount} of {g.RequiredCount} set up"));
            var ids = g.Items.Select(i => i.AssessmentId).ToList();
            var graded = ids.Count(id => studentIds.Count > 0 && markedCount.TryGetValue(id, out var n) && n >= studentIds.Count);
            work.Add(Item($"marks-{g.AssessmentTypeName}", $"{name}: marks entered", g.RequiredCount > 0 && graded >= g.RequiredCount,
                $"{graded} of {g.RequiredCount} graded"));
        }

        work.Add(Item("mapping", "Homework & lab marks mapping", readiness.HomeworkSchemeComplete && readiness.LabSchemeComplete,
            readiness.HomeworkSchemeComplete && readiness.LabSchemeComplete ? "Balanced" :
            !readiness.HomeworkSchemeComplete ? $"Homework {readiness.HomeworkScheme?.AssignedTotal:0.##}/{readiness.HomeworkScheme?.TargetMarks:0.##}" : "Lab mapping incomplete"));

        var needsComponents = readiness.LabScheme != null && (readiness.LabScheme.LabTaskMarks > 0 || readiness.LabScheme.ProjectMarks > 0);
        var componentRows = await _context.StudentComponentMarks.AsNoTracking().CountAsync(r => r.OfferedCourseId == offeredCourseId && (r.LabTaskObtained != null || r.ProjectObtained != null || r.AttendancePercent != null));
        work.Add(Item("components", "Component marks (lab tasks, project)", !needsComponents || (studentIds.Count > 0 && componentRows >= studentIds.Count),
            !needsComponents ? "Not required" : $"{componentRows} of {studentIds.Count} students"));

        var lastGenerated = await _context.OfferedCourseResultSchemes.AsNoTracking().Where(s => s.OfferedCourseId == offeredCourseId).Select(s => s.LastGeneratedAt).FirstOrDefaultAsync();
        work.Add(Item("result", "Result generated", lastGenerated != null, lastGenerated == null ? "Not generated" : $"Generated {lastGenerated:dd MMM yyyy}"));

        var cloDone = await _context.CloattainmentResults.AsNoTracking().AnyAsync(r => r.OfferedCourseId == offeredCourseId);
        work.Add(Item("clo", "CLO / PLO attainment calculated", cloDone, cloDone ? "Calculated" : "Not calculated"));

        var fcar = await _context.FcarReportInputs.AsNoTracking().AnyAsync(r => r.OfferedCourseId == offeredCourseId);
        work.Add(Item("fcar", "FCAR report filled", fcar, fcar ? "Saved" : "Not filled"));

        var folderStatus = await _context.CourseFolders.AsNoTracking().Where(f => f.OfferedCourseId == offeredCourseId).Select(f => f.FolderStatus).FirstOrDefaultAsync();
        var submitted = string.Equals(folderStatus, "Submitted", StringComparison.OrdinalIgnoreCase) || string.Equals(folderStatus, "Approved", StringComparison.OrdinalIgnoreCase);
        work.Add(Item("submitted", "Course folder submitted to HOD", submitted, string.IsNullOrWhiteSpace(folderStatus) ? "Folder not created" : submitted ? folderStatus! : "Not submitted yet"));
        groups.Add(new { title = "Course work (this section)", items = work });

        return Ok(new
        {
            offering.OfferedCourseId,
            offering.CourseTitle,
            offering.CourseCode,
            offering.SectionName,
            groups
        });
    }

    /// <summary>GET: current allocation of tasks for all sections.</summary>
    [HttpGet]
    public async Task<IActionResult> GetAllocation()
    {
        var config = await BuildConfigAsync(await _hodPrograms.GetCallerProgramFilterAsync(User));
        return Ok(config);
    }

    /// <summary>PUT: saves the HOD's allocation and updates teacher permissions to match.</summary>
    [HttpPut]
    public async Task<IActionResult> SaveAllocation([FromBody] SaveHodUploadAllocationDto dto)
    {
        if (dto.HodUserId <= 0)
        {
            return BadRequest(new { message = "hodUserId is required." });
        }

        var hodExists = await _context.Users
            .AsNoTracking()
            .AnyAsync(u => u.UserId == dto.HodUserId && u.Role.RoleName == "HOD");

        if (!hodExists)
        {
            return BadRequest(new { message = "hodUserId must be a valid HOD user." });
        }

        var items = NormalizeItems(dto);

        // Resolve every offered course in one query (was 2 queries per course).
        var itemIds = items.Select(x => x.OfferedCourseId).Distinct().ToList();
        var contexts = await (
            from oc in _context.OfferedCourses.AsNoTracking()
            join section in _context.Sections.AsNoTracking() on oc.SectionId equals section.SectionId
            join session in _context.AcademicSessions.AsNoTracking() on section.SessionId equals session.SessionId
            where itemIds.Contains(oc.OfferedCourseId)
            select new { oc.OfferedCourseId, oc.CourseId, oc.TeacherUserId, session.ProgramId }
        ).ToDictionaryAsync(x => x.OfferedCourseId);

        var resolved = items
            .Where(item => contexts.ContainsKey(item.OfferedCourseId))
            .Select(item => (Item: item, Context: contexts[item.OfferedCourseId]))
            .ToList();

        // Other HODs' programs must stay exactly as they are.
        var ownPrograms = await _hodPrograms.GetCallerProgramFilterAsync(User);
        if (ownPrograms != null && resolved.Any(x => !ownPrograms.Contains(x.Context.ProgramId)))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "This allocation has sections of a program you are not the HOD of. Refresh the page and try again."
            });
        }

        await PersistSectionAllocationsAsync(resolved.Select(x => x.Item).ToList(), dto.HodUserId, ownPrograms);

        var permissionGroups = resolved
            .GroupBy(x => (x.Context.ProgramId, x.Context.CourseId, x.Context.TeacherUserId))
            .Select(group => (
                group.Key.ProgramId,
                group.Key.CourseId,
                group.Key.TeacherUserId,
                (IReadOnlyDictionary<string, bool>)new Dictionary<string, bool>
                {
                    [TeacherPermissionTypes.ManageClos] = group.Any(x => x.Item.Clos || x.Item.FolderTemplate),
                    [TeacherPermissionTypes.ManageCloPloMapping] = group.Any(x => x.Item.CloPloMapping),
                    [TeacherPermissionTypes.ManageCloTaskMapping] = group.Any(x => x.Item.CloTaskMapping),
                    [TeacherPermissionTypes.UploadMidExamQuestions] = group.Any(x => x.Item.Mid),
                    [TeacherPermissionTypes.UploadFinalExamQuestions] = group.Any(x => x.Item.Final),
                    [TeacherPermissionTypes.UploadWeeklyContent] = group.Any(x => x.Item.FolderTemplate || x.Item.Clos)
                }))
            .ToList();

        await _permissionService.SetPermissionsBatchAsync(permissionGroups, dto.HodUserId);

        var config = await BuildConfigAsync(ownPrograms);
        return Ok(config);
    }

    /// <summary>DELETE: clears the allocations of the HOD's own programs.</summary>
    [HttpDelete]
    public async Task<IActionResult> ClearAllocation()
    {
        var ownPrograms = await _hodPrograms.GetCallerProgramFilterAsync(User);
        var allocations = await LoadAllocationRowsAsync(ownPrograms);
        if (allocations.Count > 0)
        {
            _context.HodUploadAllocations.RemoveRange(allocations);
        }

        var rows = await _context.TeacherPermissions
            .Where(p => ownPrograms == null || _context.AcademicProgramCourses.Any(pc =>
                pc.ProgramCourseId == p.ProgramCourseId && ownPrograms.Contains(pc.ProgramId)))
            .ToListAsync();
        foreach (var row in rows)
        {
            row.IsAllowed = false;
        }

        if (allocations.Count > 0 || rows.Count > 0)
        {
            await _context.SaveChangesAsync();
        }

        return Ok(new
        {
            configured = false,
            allocations = new Dictionary<string, object>(),
            updatedAt = DateTime.UtcNow
        });
    }

    /// <summary>
    /// Tasks the HOD allocated to this teacher (per course, optionally for one program).
    /// Uses the same rules as the teacher's actual permissions.
    /// </summary>
    [HttpGet("teacher/{teacherUserId:int}")]
    public async Task<IActionResult> GetTeacherTasks(int teacherUserId, [FromQuery] int? programId = null)
    {
        var offerings = await (
            from oc in _context.OfferedCourses.AsNoTracking()
            join course in _context.Courses.AsNoTracking() on oc.CourseId equals course.CourseId
            join section in _context.Sections.AsNoTracking() on oc.SectionId equals section.SectionId
            join session in _context.AcademicSessions.AsNoTracking() on section.SessionId equals session.SessionId
            where oc.TeacherUserId == teacherUserId
                  && (!programId.HasValue || programId.Value <= 0 || session.ProgramId == programId.Value)
            select new
            {
                oc.OfferedCourseId,
                oc.CourseId,
                course.CourseTitle,
                course.CourseCode,
                section.SectionName,
                section.SessionId,
                session.ProgramId
            }).ToListAsync();

        // Completion = HOD approval of the allocated work, per program course + session.
        var completion = new Dictionary<int, (bool Clos, bool Mid, bool Final, bool FolderContents)>();
        foreach (var scope in offerings.Select(o => (o.CourseId, o.ProgramId, o.SessionId)).Distinct())
        {
            var programCourseId = await _permissionService.EnsureProgramCourseAsync(scope.ProgramId, scope.CourseId);
            var closDone =
                await _contentSubmissionService.HasApprovedClosAsync(programCourseId, scope.SessionId) &&
                await _contentSubmissionService.HasApprovedMappingAsync(programCourseId, scope.SessionId, ContentSubmissionTypeCodes.CloPloMapping) &&
                await _contentSubmissionService.HasApprovedMappingAsync(programCourseId, scope.SessionId, ContentSubmissionTypeCodes.CloTaskMapping);
            var midDone = await _contentSubmissionService.GetExamReviewStatusAsync(
                programCourseId, scope.SessionId, ContentSubmissionTypeCodes.MidExam) == ContentStatuses.Approved;
            var finalDone = await _contentSubmissionService.GetExamReviewStatusAsync(
                programCourseId, scope.SessionId, ContentSubmissionTypeCodes.FinalExam) == ContentStatuses.Approved;
            var folderDone = await _contentSubmissionService.HasCurrentApprovedSubmissionAsync(
                programCourseId, scope.SessionId, ContentSubmissionTypeCodes.WeeklyContent);

            // A course taught in several sessions is done only when every session is done.
            var previous = completion.TryGetValue(scope.CourseId, out var prev) ? prev : (true, true, true, true);
            completion[scope.CourseId] = (previous.Item1 && closDone, previous.Item2 && midDone,
                previous.Item3 && finalDone, previous.Item4 && folderDone);
        }

        var hasAnyAllocations = await _context.HodUploadAllocations.AsNoTracking().AnyAsync();
        var offeredIds = offerings.Select(o => o.OfferedCourseId).ToList();
        var savedById = hasAnyAllocations
            ? await _context.HodUploadAllocations
                .AsNoTracking()
                .Where(x => offeredIds.Contains(x.OfferedCourseId))
                .ToDictionaryAsync(x => x.OfferedCourseId)
            : new Dictionary<int, HodUploadAllocation>();

        var rows = new List<(int CourseId, string CourseTitle, string CourseCode, string SectionName, HodUploadAllocationFlagsDto Flags)>();
        foreach (var o in offerings)
        {
            HodUploadAllocationFlagsDto flags;
            if (hasAnyAllocations)
            {
                // Exactly what the HOD ticked on the Allocation page.
                flags = savedById.TryGetValue(o.OfferedCourseId, out var saved)
                    ? MapSaved(saved)
                    : new HodUploadAllocationFlagsDto();
            }
            else
            {
                // Nothing saved yet: the system's default (Section A) permissions apply.
                var teacherFlags = await _permissionService.GetTeacherFlagsForOfferedCourseAsync(teacherUserId, o.OfferedCourseId);
                flags = new HodUploadAllocationFlagsDto
                {
                    Clos = teacherFlags.CanManageClos,
                    CloPloMapping = teacherFlags.CanManageCloPloMapping,
                    CloTaskMapping = teacherFlags.CanManageCloTaskMapping,
                    Mid = teacherFlags.CanUploadMidExamQuestions,
                    Final = teacherFlags.CanUploadFinalExamQuestions,
                    FolderTemplate = teacherFlags.CanUploadWeeklyContent
                };
            }

            rows.Add((o.CourseId, o.CourseTitle, o.CourseCode, o.SectionName, flags));
        }

        static bool Any(HodUploadAllocationFlagsDto f) =>
            f.Clos || f.CloPloMapping || f.CloTaskMapping || f.Mid || f.Final || f.FolderTemplate;

        var courses = rows
            .GroupBy(r => r.CourseId)
            .Select(g =>
            {
                var allocated = g.Where(r => Any(r.Flags)).ToList();
                var done = completion.TryGetValue(g.Key, out var c) ? c : (false, false, false, false);
                return new
                {
                    courseId = g.Key,
                    courseTitle = g.First().CourseTitle,
                    courseCode = g.First().CourseCode,
                    sections = g.Select(r => r.SectionName).Distinct().OrderBy(s => s).ToList(),
                    allocatedSections = allocated.Select(r => r.SectionName).Distinct().OrderBy(s => s).ToList(),
                    clos = g.Any(r => r.Flags.Clos || r.Flags.CloPloMapping || r.Flags.CloTaskMapping),
                    mid = g.Any(r => r.Flags.Mid),
                    final = g.Any(r => r.Flags.Final),
                    folderContents = g.Any(r => r.Flags.FolderTemplate),
                    closDone = done.Item1,
                    midDone = done.Item2,
                    finalDone = done.Item3,
                    folderContentsDone = done.Item4
                };
            })
            .Where(c => c.clos || c.mid || c.final || c.folderContents)
            .OrderBy(c => c.courseTitle)
            .ToList();

        return Ok(new
        {
            teacherUserId,
            programId,
            hasTasks = courses.Count > 0,
            courses
        });
    }

    /// <summary>
    /// GET offered-course/{id}: allocated tasks/permissions for one section and teacher.
    /// </summary>
    [HttpGet("offered-course/{offeredCourseId:int}")]
    public async Task<IActionResult> GetOfferedCoursePermissions(
        int offeredCourseId,
        [FromQuery] int? teacherUserId = null)
    {
        var context = await ResolveOfferedCourseAsync(offeredCourseId);
        if (context == null)
        {
            return NotFound(new { message = "Offered course not found." });
        }

        var effectiveTeacherId = teacherUserId is > 0 ? teacherUserId.Value : context.TeacherUserId;
        var flags = await _permissionService.GetTeacherFlagsForOfferedCourseAsync(effectiveTeacherId, offeredCourseId);
        var configured = flags.CanManageClos || flags.CanManageCloPloMapping || flags.CanManageCloTaskMapping
                         || flags.CanUploadMidExamQuestions || flags.CanUploadFinalExamQuestions || flags.CanUploadWeeklyContent;

        return Ok(new
        {
            offeredCourseId,
            configured,
            clos = flags.CanManageClos,
            cloPloMapping = flags.CanManageCloPloMapping,
            cloTaskMapping = flags.CanManageCloTaskMapping,
            mid = flags.CanUploadMidExamQuestions,
            final = flags.CanUploadFinalExamQuestions,
            folderTemplate = flags.CanUploadWeeklyContent,
            isAllocatedTeacher = configured && effectiveTeacherId == context.TeacherUserId
        });
    }

    /// <summary>
    /// Saves allocation rows: removes sections no longer listed, updates existing ones, adds new ones.
    /// Only touches the given programs (null = all).
    /// </summary>
    private async Task PersistSectionAllocationsAsync(
        List<HodUploadAllocationItemDto> items,
        int hodUserId,
        List<int>? programIds)
    {
        var now = DateTime.UtcNow;
        var incomingIds = items.Select(x => x.OfferedCourseId).ToHashSet();
        var existing = await LoadAllocationRowsAsync(programIds);
        var existingById = existing.ToDictionary(x => x.OfferedCourseId);

        foreach (var row in existing.Where(x => !incomingIds.Contains(x.OfferedCourseId)))
        {
            _context.HodUploadAllocations.Remove(row);
        }

        foreach (var item in items)
        {
            if (existingById.TryGetValue(item.OfferedCourseId, out var row))
            {
                CopyFlags(row, item, hodUserId, now);
            }
            else
            {
                var created = new HodUploadAllocation
                {
                    OfferedCourseId = item.OfferedCourseId
                };
                CopyFlags(created, item, hodUserId, now);
                _context.HodUploadAllocations.Add(created);
            }
        }

        await _context.SaveChangesAsync();
    }

    /// <summary>Copies the task flags from the request into a saved allocation row.</summary>
    private static void CopyFlags(
        HodUploadAllocation row,
        HodUploadAllocationItemDto item,
        int hodUserId,
        DateTime now)
    {
        row.Clos = item.Clos;
        row.CloPloMapping = item.CloPloMapping;
        row.CloTaskMapping = item.CloTaskMapping;
        row.Mid = item.Mid;
        row.Final = item.Final;
        row.FolderTemplate = item.FolderTemplate;
        row.UpdatedByHodUserId = hodUserId;
        row.UpdatedAt = now;
    }

    /// <summary>Builds the allocation page data: all sections with their saved flags.</summary>
    private async Task<object> BuildConfigAsync(List<int>? programIds)
    {
        var offerings = await _context.OfferedCourses
            .AsNoTracking()
            .Include(oc => oc.Section)
                .ThenInclude(s => s.Session)
            .Where(oc => programIds == null || programIds.Contains(oc.Section.Session.ProgramId))
            .ToListAsync();

        var savedRows = await LoadAllocationRowsAsync(programIds);
        var savedById = savedRows.ToDictionary(x => x.OfferedCourseId);
        var useSaved = savedRows.Count > 0;

        var allocations = new Dictionary<string, HodUploadAllocationFlagsDto>();
        var anyAllowed = false;
        DateTime? updatedAt = savedRows.Count > 0
            ? savedRows.Max(x => (DateTime?)x.UpdatedAt)
            : null;

        foreach (var oc in offerings)
        {
            HodUploadAllocationFlagsDto row;
            if (useSaved)
            {
                row = savedById.TryGetValue(oc.OfferedCourseId, out var saved)
                    ? MapSaved(saved)
                    : new HodUploadAllocationFlagsDto();
            }
            else
            {
                // Do not call GetTeacherFlagsAsync here — it seeds Section A and
                // made refresh look like only ~one row per course survived.
                row = new HodUploadAllocationFlagsDto();
            }

            allocations[oc.OfferedCourseId.ToString()] = row;
            if (row.Clos || row.CloPloMapping || row.CloTaskMapping || row.Mid || row.Final || row.FolderTemplate)
            {
                anyAllowed = true;
            }
        }

        return new
        {
            configured = anyAllowed,
            allocations,
            updatedAt
        };
    }

    /// <summary>Saved allocation rows of the given programs (null = all programs).</summary>
    private Task<List<HodUploadAllocation>> LoadAllocationRowsAsync(List<int>? programIds) =>
        _context.HodUploadAllocations
            .Where(a => programIds == null || _context.OfferedCourses.Any(oc =>
                oc.OfferedCourseId == a.OfferedCourseId
                && programIds.Contains(oc.Section.Session.ProgramId)))
            .ToListAsync();

    /// <summary>
    /// Reads the request items (from Items, or the older Allocations dictionary format).
    /// </summary>
    private static List<HodUploadAllocationItemDto> NormalizeItems(SaveHodUploadAllocationDto dto)
    {
        var items = dto.Items ?? new List<HodUploadAllocationItemDto>();
        if (items.Count == 0 && dto.Allocations != null)
        {
            items = dto.Allocations
                .Select(kv =>
                {
                    var row = kv.Value ?? new HodUploadAllocationFlagsDto();
                    return new HodUploadAllocationItemDto
                    {
                        OfferedCourseId = int.TryParse(kv.Key, out var id) ? id : 0,
                        Clos = row.Clos,
                        CloPloMapping = row.CloPloMapping,
                        CloTaskMapping = row.CloTaskMapping,
                        Mid = row.Mid,
                        Final = row.Final,
                        FolderTemplate = row.FolderTemplate
                    };
                })
                .Where(x => x.OfferedCourseId > 0)
                .ToList();
        }

        return items
            .Where(x => x.OfferedCourseId > 0)
            .GroupBy(x => x.OfferedCourseId)
            .Select(g => g.Last())
            .ToList();
    }

    /// <summary>Converts a saved allocation row to flags.</summary>
    private static HodUploadAllocationFlagsDto MapSaved(HodUploadAllocation row) =>
        new()
        {
            Clos = row.Clos,
            CloPloMapping = row.CloPloMapping,
            CloTaskMapping = row.CloTaskMapping,
            Mid = row.Mid,
            Final = row.Final,
            FolderTemplate = row.FolderTemplate
        };

    /// <summary>Converts teacher permission flags to allocation flags.</summary>
    private static HodUploadAllocationFlagsDto MapFlags(TeacherPermissionFlagsDto flags) =>
        new()
        {
            Clos = flags.CanManageClos,
            CloPloMapping = flags.CanManageCloPloMapping,
            CloTaskMapping = flags.CanManageCloTaskMapping,
            Mid = flags.CanUploadMidExamQuestions,
            Final = flags.CanUploadFinalExamQuestions,
            FolderTemplate = flags.CanManageClos || flags.CanUploadWeeklyContent
        };

    /// <summary>Loads a section's program, course, session and teacher info.</summary>
    private async Task<OfferedCourseAllocationContext?> ResolveOfferedCourseAsync(int offeredCourseId)
    {
        var row = await (
            from oc in _context.OfferedCourses.AsNoTracking()
            join section in _context.Sections.AsNoTracking() on oc.SectionId equals section.SectionId
            join session in _context.AcademicSessions.AsNoTracking() on section.SessionId equals session.SessionId
            where oc.OfferedCourseId == offeredCourseId
            select new
            {
                oc.OfferedCourseId,
                oc.CourseId,
                oc.TeacherUserId,
                session.ProgramId
            }).FirstOrDefaultAsync();

        if (row == null)
        {
            return null;
        }

        var programCourseId = await _permissionService.EnsureProgramCourseAsync(row.ProgramId, row.CourseId);
        return new OfferedCourseAllocationContext
        {
            OfferedCourseId = row.OfferedCourseId,
            CourseId = row.CourseId,
            TeacherUserId = row.TeacherUserId,
            ProgramId = row.ProgramId,
            ProgramCourseId = programCourseId
        };
    }

    /// <summary>Basic info about one offered course used by this controller.</summary>
    private sealed class OfferedCourseAllocationContext
    {
        public int OfferedCourseId { get; set; }
        public int CourseId { get; set; }
        public int TeacherUserId { get; set; }
        public int ProgramId { get; set; }
        public int ProgramCourseId { get; set; }
    }
}
