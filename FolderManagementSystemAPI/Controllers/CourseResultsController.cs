// API for final course results: fixed mark profile, best-of, lab/homework schemes, component marks, generate and
// view results.
using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Endpoints under api/CourseResults/offered-course/{id}.</summary>
[Route("api/[controller]")]
[ApiController]
public class CourseResultsController : ControllerBase
{
    private readonly CourseResultService _service;
    private readonly GraderAccessService _graderAccess;

    /// <summary>Receives the course result and grader access services.</summary>
    public CourseResultsController(CourseResultService service, GraderAccessService graderAccess)
    {
        _service = service;
        _graderAccess = graderAccess;
    }

    /// <summary>
    /// For graders: refuses unless the "component marks" task is assigned to them for this course (returns
    /// null when allowed).
    /// </summary>
    private async Task<ActionResult?> DenyGraderUnlessComponentAsync(int offeredCourseId)
    {
        if (!GraderAccessService.IsGrader(User))
        {
            return null;
        }

        if (!await _graderAccess.CanAccessAsync(User, offeredCourseId, GraderTaskCodes.ComponentMarks))
        {
            return BadRequest(new { message = "Component marks are not assigned to you for this course." });
        }

        return null;
    }

    /// <summary>GET readiness: whether results can be generated and what is still missing.</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/readiness")]
    public async Task<ActionResult<CourseResultReadinessDto>> GetReadiness(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetReadinessAsync(resolved.Scope));
    }

    /// <summary>GET fixed-scheme: the fixed mark split for the course's credit hours.</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/fixed-scheme")]
    public async Task<ActionResult<CourseFixedMarkingDto>> GetFixedScheme(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetFixedMarkingAsync(offeredCourseId));
    }

    /// <summary>PUT best-of: saves how many best assignments/quizzes count.</summary>
    [HttpPut("offered-course/{offeredCourseId:int}/best-of")]
    public async Task<ActionResult<CourseResultSchemeDto>> SaveBestOf(
        int offeredCourseId,
        SaveCourseResultBestOfDto dto)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, dto.TeacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        var save = await _service.SaveBestOfAsync(resolved.Scope, dto);
        if (!save.Ok || save.Scheme == null)
        {
            return BadRequest(new { message = save.Message });
        }

        return Ok(save.Scheme);
    }

    /// <summary>GET lab-scheme: the lab mark scheme.</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/lab-scheme")]
    public async Task<ActionResult<LabMarkSchemeDto>> GetLabScheme(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetLabSchemeAsync(resolved.Scope));
    }

    /// <summary>PUT lab-scheme: saves the lab mark scheme.</summary>
    [HttpPut("offered-course/{offeredCourseId:int}/lab-scheme")]
    public async Task<ActionResult<LabMarkSchemeDto>> SaveLabScheme(
        int offeredCourseId,
        SaveLabMarkSchemeDto dto)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, dto.TeacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        var save = await _service.SaveLabSchemeAsync(resolved.Scope, dto);
        if (!save.Ok || save.Scheme == null)
        {
            return BadRequest(new { message = save.Message });
        }

        return Ok(save.Scheme);
    }

    /// <summary>GET homework-scheme: the homework mark scheme.</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/homework-scheme")]
    public async Task<ActionResult<HomeworkMarkSchemeDto>> GetHomeworkScheme(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetHomeworkSchemeAsync(resolved.Scope));
    }

    /// <summary>PUT homework-scheme: saves the homework mark scheme.</summary>
    [HttpPut("offered-course/{offeredCourseId:int}/homework-scheme")]
    public async Task<ActionResult<HomeworkMarkSchemeDto>> SaveHomeworkScheme(
        int offeredCourseId,
        SaveHomeworkMarkSchemeDto dto)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, dto.TeacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        var save = await _service.SaveHomeworkSchemeAsync(resolved.Scope, dto);
        if (!save.Ok || save.Scheme == null)
        {
            return BadRequest(new { message = save.Message });
        }

        return Ok(save.Scheme);
    }

    /// <summary>POST generate: calculates and saves the results of all students.</summary>
    [HttpPost("offered-course/{offeredCourseId:int}/generate")]
    public async Task<ActionResult<CourseResultGridDto>> Generate(
        int offeredCourseId,
        GenerateCourseResultDto dto)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, dto.TeacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        var generate = await _service.GenerateAsync(resolved.Scope, dto.TeacherUserId);
        if (!generate.Ok || generate.Grid == null)
        {
            return BadRequest(new { message = generate.Message });
        }

        return Ok(generate.Grid);
    }

    /// <summary>GET results: the saved results grid.</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/results")]
    public async Task<ActionResult<CourseResultGridDto>> GetResults(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetResultsAsync(resolved.Scope));
    }

    /// <summary>
    /// GET component-marks: attendance/lab/project/extra marks sheet (graders need the task).
    /// </summary>
    [HttpGet("offered-course/{offeredCourseId:int}/component-marks")]
    public async Task<ActionResult<ComponentMarksSheetDto>> GetComponentMarks(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        if (await DenyGraderUnlessComponentAsync(offeredCourseId) is { } denied)
        {
            return denied;
        }

        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetComponentMarksSheetAsync(resolved.Scope));
    }

    /// <summary>PUT component-marks: saves the component marks sheet (graders need the task).</summary>
    [HttpPut("offered-course/{offeredCourseId:int}/component-marks")]
    public async Task<ActionResult<ComponentMarksSheetDto>> SaveComponentMarks(
        int offeredCourseId,
        SaveComponentMarksDto dto)
    {
        if (await DenyGraderUnlessComponentAsync(offeredCourseId) is { } denied)
        {
            return denied;
        }

        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, dto.TeacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        var save = await _service.SaveComponentMarksAsync(resolved.Scope, dto);
        if (!save.Ok || save.Sheet == null)
        {
            return BadRequest(new { message = save.Message });
        }

        return Ok(save.Sheet);
    }
}
