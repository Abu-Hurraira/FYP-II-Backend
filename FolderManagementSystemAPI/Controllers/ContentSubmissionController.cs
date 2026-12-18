// API for teachers to see the review status of their course content and submit it to the HOD.
using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Models;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Endpoints under api/ContentSubmission.</summary>
[Route("api/[controller]")]
[ApiController]
public class ContentSubmissionController : ControllerBase
{
    private readonly ContentSubmissionService _contentSubmissionService;
    private readonly FolderManagementDbContext _context;
    private readonly NotificationService _notificationService;

    /// <summary>Receives the content submission and notification services.</summary>
    public ContentSubmissionController(
        ContentSubmissionService contentSubmissionService,
        FolderManagementDbContext context,
        NotificationService notificationService)
    {
        _contentSubmissionService = contentSubmissionService;
        _context = context;
        _notificationService = notificationService;
    }

    /// <summary>
    /// GET program-course/{id}/status: review status of each content type (CLOs, weekly content, mappings,
    /// papers).
    /// </summary>
    [HttpGet("program-course/{programCourseId:int}/status")]
    public async Task<ActionResult<IEnumerable<ContentTypeStatusDto>>> GetContentStatuses(
        int programCourseId,
        [FromQuery] int teacherUserId,
        [FromQuery] int? sessionId = null,
        [FromQuery] int? offeredCourseId = null)
    {
        try
        {
            var statuses = await _contentSubmissionService.GetStatusesAsync(
                programCourseId,
                teacherUserId,
                sessionId,
                offeredCourseId);

            return Ok(statuses);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// POST program-course/{id}/submit: sends one content type for HOD review and notifies the HODs.
    /// </summary>
    [HttpPost("program-course/{programCourseId:int}/submit")]
    public async Task<ActionResult<SubmitContentResultDto>> SubmitForReview(
        int programCourseId,
        SubmitContentForReviewDto dto)
    {
        try
        {
            var result = await _contentSubmissionService.SubmitForReviewAsync(programCourseId, dto);

            var courseInfo = await (
                from pc in _context.AcademicProgramCourses.AsNoTracking()
                join course in _context.Courses.AsNoTracking() on pc.CourseId equals course.CourseId
                where pc.ProgramCourseId == programCourseId
                select new { course.CourseTitle, course.CourseCode, pc.ProgramId }).FirstOrDefaultAsync();

            var courseTitle = courseInfo?.CourseTitle ?? "course";
            var contentTypeName = dto.ContentTypeCode switch
            {
                ContentSubmissionTypeCodes.WeeklyContent => "Weekly content",
                ContentSubmissionTypeCodes.Clos => "CLOs",
                ContentSubmissionTypeCodes.CloPloMapping => "CLO-PLO mapping",
                ContentSubmissionTypeCodes.CloTaskMapping => "CLO-Task mapping",
                ContentSubmissionTypeCodes.MidExam => "Mid Exam Paper",
                ContentSubmissionTypeCodes.FinalExam => "Final Exam Paper",
                _ => dto.ContentTypeCode
            };

            await _notificationService.NotifyProgramHodAsync(
                courseInfo?.ProgramId ?? 0,
                $"{contentTypeName} submitted for review",
                $"{contentTypeName} for {courseTitle} was submitted and awaits HOD approval.",
                dto.ContentTypeCode,
                result.SubmissionId);

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
