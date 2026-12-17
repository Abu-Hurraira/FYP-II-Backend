// API for CLO/PLO attainment: marks sheets per assessment, CLO assessment design, calculation, results and
// dashboards.
using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Endpoints under api/CloAttainment.</summary>
[Route("api/[controller]")]
[ApiController]
public class CloAttainmentController : ControllerBase
{
    private readonly CloAttainmentService _service;
    private readonly GraderAccessService _graderAccess;
    private readonly CourseResultService _courseResults;

    /// <summary>Receives the CLO attainment and grader access services.</summary>
    public CloAttainmentController(
        CloAttainmentService service,
        GraderAccessService graderAccess,
        CourseResultService courseResults)
    {
        _service = service;
        _graderAccess = graderAccess;
        _courseResults = courseResults;
    }

    /// <summary>GET offered-course/{id}/students: students enrolled in the section.</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/students")]
    public async Task<ActionResult<IEnumerable<CloAttainmentStudentDto>>> GetStudents(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetStudentsAsync(resolved.Scope));
    }

    /// <summary>
    /// GET assessments/{id}/marks-sheet: question-wise marks sheet of a paper (graders need the marks task).
    /// </summary>
    [HttpGet("assessments/{assessmentId:int}/marks-sheet")]
    public async Task<ActionResult<AssessmentMarksSheetDto>> GetMarksSheet(
        int assessmentId,
        [FromQuery] int teacherUserId,
        [FromQuery] int offeredCourseId)
    {
        if (await DenyGraderUnlessMarksAsync(offeredCourseId, assessmentId) is { } denied)
        {
            return denied;
        }

        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        var sheetResult = await _service.GetMarksSheetAsync(assessmentId, resolved.Scope);
        if (!sheetResult.Ok || sheetResult.Sheet == null)
        {
            return BadRequest(new { message = sheetResult.Message });
        }

        return Ok(sheetResult.Sheet);
    }

    /// <summary>
    /// PUT assessments/{id}/marks-sheet: saves question-wise marks (graders need the marks task).
    /// </summary>
    [HttpPut("assessments/{assessmentId:int}/marks-sheet")]
    public async Task<ActionResult<AssessmentMarksSheetDto>> SaveMarksSheet(
        int assessmentId,
        [FromQuery] int offeredCourseId,
        SaveAssessmentMarksDto dto)
    {
        if (await DenyGraderUnlessMarksAsync(offeredCourseId, assessmentId) is { } denied)
        {
            return denied;
        }

        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, dto.TeacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        var save = await _service.SaveMarksSheetAsync(assessmentId, resolved.Scope, dto);
        if (!save.Ok)
        {
            return BadRequest(new { message = save.Message });
        }

        // Paper marks changed: keep an already generated course result in step.
        await _courseResults.RefreshGeneratedResultsAsync(offeredCourseId);

        var sheetResult = await _service.GetMarksSheetAsync(assessmentId, resolved.Scope);
        if (!sheetResult.Ok || sheetResult.Sheet == null)
        {
            return BadRequest(new { message = sheetResult.Message });
        }

        return Ok(sheetResult.Sheet);
    }

    /// <summary>GET offered-course/{id}/design: the CLO-Task design grid (% of each CLO per assessment type).</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/design")]
    public async Task<ActionResult<CloAssessmentDesignDto>> GetDesign(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetDesignAsync(resolved.Scope));
    }

    /// <summary>PUT offered-course/{id}/design/cell: saves one cell (assessment type x CLO %) of the design grid.</summary>
    [HttpPut("offered-course/{offeredCourseId:int}/design/cell")]
    public async Task<ActionResult<CloAssessmentDesignDto>> SaveDesignCell(
        int offeredCourseId,
        SaveCloAssessmentDesignCellDto dto)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, dto.TeacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        var save = await _service.SaveDesignCellAsync(resolved.Scope, dto);
        if (!save.Ok || save.Design == null)
        {
            return BadRequest(new { message = save.Message });
        }

        return Ok(save.Design);
    }

    /// <summary>
    /// POST offered-course/{id}/calculate: calculates CLO and PLO attainment for the section.
    /// </summary>
    [HttpPost("offered-course/{offeredCourseId:int}/calculate")]
    public async Task<ActionResult<SubjectAttainmentBundleDto>> Calculate(
        int offeredCourseId,
        CalculateCloAttainmentDto dto)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, dto.TeacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        var bundle = await _service.CalculateAllAsync(resolved.Scope, dto.TeacherUserId);
        return Ok(bundle);
    }

    /// <summary>GET offered-course/{id}/results: CLO attainment results per student.</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/results")]
    public async Task<ActionResult<CloAttainmentResultsDto>> GetResults(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetSavedResultsAsync(resolved.Scope));
    }

    /// <summary>GET offered-course/{id}/plo-results: PLO attainment results.</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/plo-results")]
    public async Task<ActionResult<PloAttainmentResultsDto>> GetPloResults(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetSavedPloResultsAsync(resolved.Scope));
    }

    /// <summary>GET offered-course/{id}/dashboard: attainment summary for charts.</summary>
    [HttpGet("offered-course/{offeredCourseId:int}/dashboard")]
    public async Task<ActionResult<SubjectAttainmentDashboardDto>> GetDashboard(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetDashboardAsync(resolved.Scope));
    }

    /// <summary>
    /// Master Folder Assessment panel: design matrix + local/weighted completion + counts.
    /// </summary>
    [HttpGet("offered-course/{offeredCourseId:int}/assessment-folder-overview")]
    public async Task<ActionResult<AssessmentFolderOverviewDto>> GetAssessmentFolderOverview(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetAssessmentFolderOverviewAsync(resolved.Scope));
    }

    /// <summary>
    /// GET offered-course/{id}/student-plo-results: each student's PLO results in this course.
    /// </summary>
    [HttpGet("offered-course/{offeredCourseId:int}/student-plo-results")]
    public async Task<ActionResult<StudentPloResultsDto>> GetStudentPloResults(
        int offeredCourseId,
        [FromQuery] int teacherUserId)
    {
        var resolved = await _service.TryResolveScopeAsync(offeredCourseId, teacherUserId);
        if (!resolved.Ok || resolved.Scope == null)
        {
            return BadRequest(new { message = resolved.Message });
        }

        return Ok(await _service.GetStudentPloResultsAsync(resolved.Scope));
    }

    /// <summary>
    /// GET program/{p}/student/{s}/plo-summary: a student's PLO summary across the whole program.
    /// </summary>
    [HttpGet("program/{programId:int}/student/{studentId:int}/plo-summary")]
    public async Task<ActionResult<StudentProgramPloSummaryDto>> GetStudentProgramPloSummary(
        int programId,
        int studentId)
    {
        var summary = await _service.GetStudentProgramPloSummaryAsync(programId, studentId);
        if (summary == null)
        {
            return NotFound(new { message = "Student not found." });
        }

        return Ok(summary);
    }

    /// <summary>Student × PLO matrix with per-course PLO attainment and CLO improvement suggestions.</summary>
    [HttpGet("program/{programId:int}/student/{studentId:int}/plo-matrix")]
    public async Task<ActionResult<StudentPloMatrixDto>> GetStudentPloMatrix(int programId, int studentId)
    {
        var matrix = await _service.GetStudentPloMatrixAsync(programId, studentId);
        if (matrix == null)
        {
            return NotFound(new { message = "Student not found." });
        }

        return Ok(matrix);
    }


    /// <summary>
    /// For graders: refuses unless entering marks for this paper is assigned to them (returns null when
    /// allowed).
    /// </summary>
    private async Task<ActionResult?> DenyGraderUnlessMarksAsync(int offeredCourseId, int assessmentId)
    {
        if (!GraderAccessService.IsGrader(User))
        {
            return null;
        }

        var taskCode = await _graderAccess.MarksTaskCodeForAssessmentAsync(assessmentId);
        if (string.IsNullOrWhiteSpace(taskCode)
            || !await _graderAccess.CanAccessAsync(User, offeredCourseId, taskCode))
        {
            return BadRequest(new { message = "Entering marks for this paper is not assigned to you." });
        }

        return null;
    }
}
