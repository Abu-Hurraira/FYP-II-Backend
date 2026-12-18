// Answers "which programs does this HOD head?" and "which program does this record belong to?".
// Used by HodProgramScopeFilter and by every list that must show an HOD only their own programs.
using System.Security.Claims;
using FolderManagementSystemAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Services;

/// <summary>Links HOD users to their programs (AcademicPrograms.HODUserID).</summary>
public class HodProgramService
{
    public const string HodRole = "HOD";

    /// <summary>The program (and course, when known) that a record belongs to.</summary>
    public sealed record ProgramScope(int ProgramId, int? CourseId);

    private readonly FolderManagementDbContext _context;

    /// <summary>Receives the database context.</summary>
    public HodProgramService(FolderManagementDbContext context)
    {
        _context = context;
    }

    /// <summary>The logged-in user's role name, read from the token.</summary>
    public static string GetRole(ClaimsPrincipal? user) =>
        user?.FindFirstValue(JwtTokenService.RoleClaim)
        ?? user?.FindFirstValue(ClaimTypes.Role)
        ?? string.Empty;

    /// <summary>The caller's user ID when the caller is an HOD; null for every other role.</summary>
    public static int? GetHodCallerId(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true
            || !GetRole(user).Equals(HodRole, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return int.TryParse(user.FindFirstValue(JwtTokenService.UserIdClaim), out var id) ? id : 0;
    }

    /// <summary>IDs of the programs this user is HOD of (empty when they have not created any).</summary>
    public async Task<List<int>> GetHeadedProgramIdsAsync(int hodUserId) =>
        await _context.AcademicPrograms.AsNoTracking()
            .Where(p => p.HodUserId == hodUserId)
            .Select(p => p.ProgramId)
            .ToListAsync();

    /// <summary>
    /// Program filter for lists: null = no limit (caller is not an HOD), otherwise the HOD's own programs.
    /// </summary>
    public async Task<List<int>?> GetCallerProgramFilterAsync(ClaimsPrincipal user)
    {
        var hodId = GetHodCallerId(user);
        return hodId == null ? null : await GetHeadedProgramIdsAsync(hodId.Value);
    }

    /// <summary>True when the user is the HOD of this program.</summary>
    public async Task<bool> IsHodOfProgramAsync(int userId, int programId) =>
        await _context.AcademicPrograms.AsNoTracking()
            .AnyAsync(p => p.ProgramId == programId && p.HodUserId == userId);

    /// <summary>
    /// Other HODs' programs that use this course, e.g. "BSAI, BSSS" (null when none). The course list is shared,
    /// so changing such a course would also change those programs.
    /// </summary>
    public async Task<string?> GetOtherHodProgramsUsingCourseAsync(int hodUserId, int courseId)
    {
        var programs = await (
            from pc in _context.AcademicProgramCourses.AsNoTracking()
            join p in _context.AcademicPrograms.AsNoTracking() on pc.ProgramId equals p.ProgramId
            where pc.CourseId == courseId && (p.HodUserId == null || p.HodUserId != hodUserId)
            orderby p.ProgramCode
            select p.ProgramCode ?? p.ProgramName).ToListAsync();
        return programs.Count == 0 ? null : string.Join(", ", programs);
    }

    /// <summary>
    /// True when the user teaches in this program (or this exact course of it, when a course is given).
    /// HODs also teach, and their own classes can be in another HOD's program.
    /// </summary>
    public async Task<bool> TeachesInAsync(int userId, ProgramScope scope) =>
        await _context.OfferedCourses.AsNoTracking()
            .AnyAsync(oc =>
                oc.TeacherUserId == userId
                && oc.Section.Session.ProgramId == scope.ProgramId
                && (scope.CourseId == null || oc.CourseId == scope.CourseId));

    /// <summary>
    /// Finds the program of a record from its ID. idName is the parameter name, e.g. "offeredCourseId".
    /// Returns null when the name is not program data or the record does not exist.
    /// </summary>
    public async Task<ProgramScope?> ResolveAsync(string idName, int id)
    {
        switch (idName.ToLowerInvariant())
        {
            case "programid":
            case "targetprogramid":
                return new ProgramScope(id, null);

            case "sessionid":
                return await _context.AcademicSessions.AsNoTracking()
                    .Where(x => x.SessionId == id)
                    .Select(x => new ProgramScope(x.ProgramId, null)).FirstOrDefaultAsync();

            case "sectionid":
                return await _context.Sections.AsNoTracking()
                    .Where(x => x.SectionId == id)
                    .Select(x => new ProgramScope(x.Session.ProgramId, null)).FirstOrDefaultAsync();

            case "studentid":
                return await _context.Students.AsNoTracking()
                    .Where(x => x.StudentId == id)
                    .Select(x => new ProgramScope(x.Section.Session.ProgramId, null)).FirstOrDefaultAsync();

            case "peoid":
                return await _context.Peos.AsNoTracking()
                    .Where(x => x.Peoid == id)
                    .Select(x => new ProgramScope(x.ProgramId, null)).FirstOrDefaultAsync();

            case "ploid":
                return await _context.Plos.AsNoTracking()
                    .Where(x => x.Ploid == id)
                    .Select(x => new ProgramScope(x.ProgramId, null)).FirstOrDefaultAsync();

            case "offeredcourseid":
            case "currentofferedcourseid":
                return await _context.OfferedCourses.AsNoTracking()
                    .Where(x => x.OfferedCourseId == id)
                    .Select(x => new ProgramScope(x.Section.Session.ProgramId, x.CourseId)).FirstOrDefaultAsync();

            case "programcourseid":
                return await _context.AcademicProgramCourses.AsNoTracking()
                    .Where(x => x.ProgramCourseId == id)
                    .Select(x => new ProgramScope(x.ProgramId, x.CourseId)).FirstOrDefaultAsync();

            case "submissionid":
                return await (
                    from s in _context.ProgramCourseContentSubmissions.AsNoTracking()
                    join pc in _context.AcademicProgramCourses.AsNoTracking() on s.ProgramCourseId equals pc.ProgramCourseId
                    where s.SubmissionId == id
                    select new ProgramScope(pc.ProgramId, pc.CourseId)).FirstOrDefaultAsync();

            case "cloid":
                return await (
                    from c in _context.Clos.AsNoTracking()
                    join pc in _context.AcademicProgramCourses.AsNoTracking() on c.ProgramCourseId equals pc.ProgramCourseId
                    where c.Cloid == id
                    select new ProgramScope(pc.ProgramId, pc.CourseId)).FirstOrDefaultAsync();

            case "mappingid":
                return await (
                    from m in _context.ProgramCoursePlomappings.AsNoTracking()
                    join pc in _context.AcademicProgramCourses.AsNoTracking() on m.ProgramCourseId equals pc.ProgramCourseId
                    where m.MappingId == id
                    select new ProgramScope(pc.ProgramId, pc.CourseId)).FirstOrDefaultAsync();

            case "assessmentid":
                return await (
                    from a in _context.Assessments.AsNoTracking()
                    join oc in _context.OfferedCourses.AsNoTracking() on a.OfferedCourseId equals oc.OfferedCourseId
                    where a.AssessmentId == id
                    select new ProgramScope(oc.Section.Session.ProgramId, oc.CourseId)).FirstOrDefaultAsync();

            case "directoryid":
                return await (
                    from d in _context.CourseFolderDirectories.AsNoTracking()
                    join f in _context.CourseFolders.AsNoTracking() on d.CourseFolderId equals f.CourseFolderId
                    join oc in _context.OfferedCourses.AsNoTracking() on f.OfferedCourseId equals oc.OfferedCourseId
                    where d.DirectoryId == id
                    select new ProgramScope(oc.Section.Session.ProgramId, oc.CourseId)).FirstOrDefaultAsync();

            case "fileid":
                return await (
                    from file in _context.CourseFolderFiles.AsNoTracking()
                    join d in _context.CourseFolderDirectories.AsNoTracking() on file.DirectoryId equals d.DirectoryId
                    join f in _context.CourseFolders.AsNoTracking() on d.CourseFolderId equals f.CourseFolderId
                    join oc in _context.OfferedCourses.AsNoTracking() on f.OfferedCourseId equals oc.OfferedCourseId
                    where file.FileId == id
                    select new ProgramScope(oc.Section.Session.ProgramId, oc.CourseId)).FirstOrDefaultAsync();

            default:
                return null;
        }
    }
}
