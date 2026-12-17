// API for grader tasks: a grader sees their assigned courses/tasks; a teacher views and saves the tasks given to
// their graders.
using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Endpoints under api/GraderTasks.</summary>
[Route("api/[controller]")]
[ApiController]
public class GraderTasksController : ControllerBase
{
    private readonly GraderAccessService _graderAccess;
    private readonly NotificationService _notifications;

    /// <summary>Receives the grader access and notification services.</summary>
    public GraderTasksController(GraderAccessService graderAccess, NotificationService notifications)
    {
        _graderAccess = graderAccess;
        _notifications = notifications;
    }

    /// <summary>GET mine: the logged-in grader's assigned courses and tasks.</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<IEnumerable<GraderAssignedCourseDto>>> GetMine()
    {
        var userId = GraderAccessService.GetUserId(User);
        if (!userId.HasValue)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        if (!GraderAccessService.IsGrader(User))
        {
            return BadRequest(new { message = "Only graders can load assigned tasks." });
        }

        return Ok(await _graderAccess.GetMineAsync(userId.Value));
    }

    /// <summary>
    /// GET teacher/{id}: the teacher's grader tasks page (graders, courses and assigned tasks).
    /// </summary>
    [HttpGet("teacher/{teacherUserId:int}")]
    public async Task<ActionResult<TeacherGraderTasksPageDto>> GetTeacherPage(
        int teacherUserId,
        [FromQuery] int? programId = null)
    {
        var callerId = GraderAccessService.GetUserId(User);
        if (!callerId.HasValue)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        if (callerId.Value != teacherUserId && !GraderAccessService.IsGrader(User))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only view your own graders." });
        }

        return Ok(await _graderAccess.GetTeacherPageAsync(teacherUserId, programId));
    }

    /// <summary>
    /// PUT: saves the tasks a teacher assigns to graders (teacher can only change their own).
    /// </summary>
    [HttpPut]
    public async Task<ActionResult<TeacherGraderTasksPageDto>> Save(SaveGraderTasksDto dto)
    {
        var callerId = GraderAccessService.GetUserId(User);
        if (!callerId.HasValue)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        if (callerId.Value != dto.TeacherUserId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only assign tasks for yourself." });
        }

        try
        {
            await _graderAccess.SaveAsync(dto.TeacherUserId, dto);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }

        var page = await _graderAccess.GetTeacherPageAsync(dto.TeacherUserId, dto.ProgramId);
        var grader = page.Graders.FirstOrDefault(g => g.GraderAllocationId == dto.GraderAllocationId);
        var course = grader?.Courses.FirstOrDefault(c => c.OfferedCourseId == dto.OfferedCourseId);
        if (grader != null && course != null)
        {
            var assigned = course.Tasks.Where(t => t.Assigned).Select(t => t.Label).ToList();
            var summary = assigned.Count == 0
                ? "No tasks are assigned on this course now."
                : string.Join(", ", assigned);
            try
            {
                await _notifications.CreateAsync(
                    grader.GraderUserId,
                    "Tasks assigned",
                    $"{course.TeacherName} assigned you tasks on {course.CourseCode} {course.SectionName}: {summary}",
                    "GraderTask",
                    dto.OfferedCourseId);
            }
            catch
            {
                // Task save already succeeded; notification must not fail the request.
            }
        }

        return Ok(page);
    }
}
