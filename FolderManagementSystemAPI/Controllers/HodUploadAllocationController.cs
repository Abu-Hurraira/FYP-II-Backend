using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Models;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
public class HodUploadAllocationController : ControllerBase
{
    private readonly FolderManagementDbContext _context;
    private readonly TeacherPermissionService _permissionService;
    private readonly ContentSubmissionService _contentSubmissionService;

    public HodUploadAllocationController(
        FolderManagementDbContext context,
        TeacherPermissionService permissionService,
        ContentSubmissionService contentSubmissionService)
    {
        _context = context;
        _permissionService = permissionService;
        _contentSubmissionService = contentSubmissionService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAllocation()
    {
        var config = await BuildConfigAsync();
        return Ok(config);
    }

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

        await PersistSectionAllocationsAsync(resolved.Select(x => x.Item).ToList(), dto.HodUserId);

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

        var config = await BuildConfigAsync();
        return Ok(config);
    }

    [HttpDelete]
    public async Task<IActionResult> ClearAllocation()
    {
        var allocations = await _context.HodUploadAllocations.ToListAsync();
        if (allocations.Count > 0)
        {
            _context.HodUploadAllocations.RemoveRange(allocations);
        }

        var rows = await _context.TeacherPermissions.ToListAsync();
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

    private async Task PersistSectionAllocationsAsync(
        List<HodUploadAllocationItemDto> items,
        int hodUserId)
    {
        var now = DateTime.UtcNow;
        var incomingIds = items.Select(x => x.OfferedCourseId).ToHashSet();
        var existing = await _context.HodUploadAllocations.ToListAsync();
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

    private async Task<object> BuildConfigAsync()
    {
        var offerings = await _context.OfferedCourses
            .AsNoTracking()
            .Include(oc => oc.Section)
                .ThenInclude(s => s.Session)
            .ToListAsync();

        var savedRows = await _context.HodUploadAllocations
            .AsNoTracking()
            .ToListAsync();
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

    private sealed class OfferedCourseAllocationContext
    {
        public int OfferedCourseId { get; set; }
        public int CourseId { get; set; }
        public int TeacherUserId { get; set; }
        public int ProgramId { get; set; }
        public int ProgramCourseId { get; set; }
    }
}
