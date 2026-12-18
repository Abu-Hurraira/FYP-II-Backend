// API used by the HOD to view and change what each teacher may do in a course (manage CLOs, upload weekly
// content, etc.).
using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Models;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Endpoints under api/TeacherPermissions.</summary>
[Route("api/[controller]")]
[ApiController]
public class TeacherPermissionsController : ControllerBase
{
    private readonly FolderManagementDbContext _context;
    private readonly TeacherPermissionService _permissionService;
    private readonly HodProgramService _hodPrograms;

    /// <summary>Receives the database context and the teacher permission service.</summary>
    public TeacherPermissionsController(
        FolderManagementDbContext context,
        TeacherPermissionService permissionService,
        HodProgramService hodPrograms)
    {
        _context = context;
        _permissionService = permissionService;
        _hodPrograms = hodPrograms;
    }

    /// <summary>
    /// GET courses/{courseId}: teachers of a course grouped with their current permissions.
    /// </summary>
    [HttpGet("courses/{courseId:int}")]
    public async Task<ActionResult<IEnumerable<HodTeacherPermissionGroupDto>>> GetCoursePermissionGroups(
        int courseId)
    {
        var courseExists = await _context.Courses.AnyAsync(x => x.CourseId == courseId);

        if (!courseExists)
        {
            return NotFound(new { message = "Course not found." });
        }

        var groups = await _permissionService.GetPermissionGroupsForCourseAsync(courseId);
        var ownPrograms = await _hodPrograms.GetCallerProgramFilterAsync(User);
        return Ok(groups.Where(g => ownPrograms == null || ownPrograms.Contains(g.ProgramId)).ToList());
    }

    /// <summary>
    /// PUT programs/{p}/courses/{c}/teachers/{t}: HOD turns a permission on or off for a teacher.
    /// </summary>
    [HttpPut("programs/{programId:int}/courses/{courseId:int}/teachers/{teacherUserId:int}")]
    public async Task<ActionResult<UpdateTeacherPermissionResultDto>> UpdateTeacherPermission(
        int programId,
        int courseId,
        int teacherUserId,
        UpdateTeacherPermissionDto dto)
    {
        // Lightweight existence check (no Role Include graph).
        var hodExists = await _context.Users
            .AsNoTracking()
            .AnyAsync(u =>
                u.UserId == dto.HodUserId &&
                u.Role.RoleName == "HOD");

        if (!hodExists)
        {
            return BadRequest(new { message = "HODUserId must be a valid HOD user." });
        }

        try
        {
            var result = await _permissionService.SetPermissionAsync(
                programId,
                courseId,
                teacherUserId,
                dto.PermissionType,
                dto.IsAllowed,
                dto.HodUserId);

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
