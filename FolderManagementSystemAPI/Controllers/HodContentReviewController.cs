// API for the HOD to review content teachers submitted (CLOs, weekly content, mappings, papers): queue, details,
// approve, reject.
using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Models;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Endpoints under api/HodContentReview.</summary>
[Route("api/[controller]")]
[ApiController]
public class HodContentReviewController : ControllerBase
{
    private readonly ContentSubmissionService _contentSubmissionService;
    private readonly FolderManagementDbContext _context;
    private readonly NotificationService _notificationService;

    /// <summary>Receives the content submission and notification services.</summary>
    public HodContentReviewController(
        ContentSubmissionService contentSubmissionService,
        FolderManagementDbContext context,
        NotificationService notificationService)
    {
        _contentSubmissionService = contentSubmissionService;
        _context = context;
        _notificationService = notificationService;
    }

    /// <summary>GET {hodUserId}/queue: submissions waiting for this HOD's review.</summary>
    [HttpGet("{hodUserId:int}/queue")]
    public async Task<ActionResult<IEnumerable<HodContentReviewItemDto>>> GetReviewQueue(int hodUserId)
    {
        try
        {
            var queue = await _contentSubmissionService.GetReviewQueueAsync(hodUserId);
            return Ok(queue);
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>GET {submissionId}/details: everything in one submission.</summary>
    [HttpGet("{submissionId:int}/details")]
    public async Task<ActionResult<HodContentSubmissionDetailDto>> GetSubmissionDetails(
        int submissionId,
        [FromQuery] int hodUserId)
    {
        try
        {
            var details = await _contentSubmissionService.GetSubmissionDetailsAsync(submissionId, hodUserId);
            return Ok(details);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>POST {submissionId}/approve: approves the submission and notifies the teacher.</summary>
    [HttpPost("{submissionId:int}/approve")]
    public async Task<ActionResult<ReviewContentResultDto>> ApproveSubmission(
        int submissionId,
        ReviewContentSubmissionDto dto)
    {
        try
        {
            var result = await _contentSubmissionService.ApproveAsync(submissionId, dto);
            await NotifySubmitterAsync(submissionId, true, dto.HodFeedback);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// POST {submissionId}/reject: rejects the submission with feedback and notifies the teacher.
    /// </summary>
    [HttpPost("{submissionId:int}/reject")]
    public async Task<ActionResult<ReviewContentResultDto>> RejectSubmission(
        int submissionId,
        ReviewContentSubmissionDto dto)
    {
        try
        {
            var result = await _contentSubmissionService.RejectAsync(submissionId, dto);
            await NotifySubmitterAsync(submissionId, false, dto.HodFeedback);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>Sends the teacher who submitted a notification about the HOD's decision.</summary>
    private async Task NotifySubmitterAsync(
        int submissionId,
        bool approved,
        string? hodFeedback)
    {
        var submission = await _context.ProgramCourseContentSubmissions
            .Include(s => s.ContentType)
            .FirstOrDefaultAsync(s => s.SubmissionId == submissionId);

        if (submission == null) return;

        var courseInfo = await (
            from pc in _context.AcademicProgramCourses.AsNoTracking()
            join course in _context.Courses.AsNoTracking() on pc.CourseId equals course.CourseId
            where pc.ProgramCourseId == submission.ProgramCourseId
            select new { course.CourseTitle, course.CourseCode }).FirstOrDefaultAsync();

        var courseTitle = courseInfo?.CourseTitle ?? "course";
        var contentTypeName = submission.ContentType?.ContentTypeCode == ContentSubmissionTypeCodes.WeeklyContent
            ? "Weekly content"
            : (submission.ContentType?.ContentTypeName ?? "Content");

        var title = approved
            ? $"{contentTypeName} approved"
            : $"{contentTypeName} returned for revision";

        var message = approved
            ? $"{contentTypeName} for {courseTitle} has been approved by the HOD. Topics and course progress are now active."
            : $"{contentTypeName} for {courseTitle} was rejected by the HOD. Feedback: {hodFeedback?.Trim()}";

        await _notificationService.CreateAsync(
            submission.SubmittedByUserId,
            title,
            message,
            submission.ContentType?.ContentTypeCode ?? "Content",
            submission.SubmissionId);
    }
}
