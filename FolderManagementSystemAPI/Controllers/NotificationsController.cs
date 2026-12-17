using FolderManagementSystemAPI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
public class NotificationsController : ControllerBase
{
    private readonly FolderManagementDbContext _context;

    public NotificationsController(FolderManagementDbContext context)
    {
        _context = context;
    }

    [HttpGet("user/{userId:int}")]
    public async Task<IActionResult> GetUserNotifications(int userId)
    {
        var notifications = await _context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new
            {
                n.NotificationId,
                n.UserId,
                n.NotificationTitle,
                n.NotificationMessage,
                n.NotificationType,
                n.RelatedId,
                n.IsRead,
                n.CreatedAt
            })
            .ToListAsync();

        // "Submitted for review" notifications keep their original text; attach the
        // submission's current status so the list shows Approved / Needs Revision after review.
        var submissionTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CLOs", "CloPloMapping", "CloTaskMapping", "WeeklyContent", "MidExam", "FinalExam"
        };
        var submissionIds = notifications
            .Where(n => n.RelatedId.HasValue && submissionTypes.Contains(n.NotificationType ?? string.Empty))
            .Select(n => n.RelatedId!.Value)
            .Distinct()
            .ToList();
        var folderCourseIds = notifications
            .Where(n => n.RelatedId.HasValue &&
                        string.Equals(n.NotificationType, "CourseFolderSubmitted", StringComparison.OrdinalIgnoreCase))
            .Select(n => n.RelatedId!.Value)
            .Distinct()
            .ToList();

        var submissionStatus = submissionIds.Count == 0
            ? new Dictionary<int, string>()
            : await _context.ProgramCourseContentSubmissions
                .AsNoTracking()
                .Where(s => submissionIds.Contains(s.SubmissionId))
                .ToDictionaryAsync(s => s.SubmissionId, s => s.SubmissionStatus ?? string.Empty);
        var folderStatus = folderCourseIds.Count == 0
            ? new Dictionary<int, string>()
            : (await _context.CourseFolders
                .AsNoTracking()
                .Where(f => folderCourseIds.Contains(f.OfferedCourseId))
                .Select(f => new { f.OfferedCourseId, f.CourseFolderId, f.FolderStatus })
                .ToListAsync())
                .GroupBy(f => f.OfferedCourseId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(f => f.CourseFolderId).First().FolderStatus ?? string.Empty);

        var result = notifications.Select(n =>
        {
            string? currentStatus = null;
            if (n.RelatedId.HasValue)
            {
                if (submissionTypes.Contains(n.NotificationType ?? string.Empty))
                {
                    currentStatus = submissionStatus.GetValueOrDefault(n.RelatedId.Value);
                }
                else if (string.Equals(n.NotificationType, "CourseFolderSubmitted", StringComparison.OrdinalIgnoreCase))
                {
                    currentStatus = folderStatus.GetValueOrDefault(n.RelatedId.Value);
                }
            }

            return new
            {
                n.NotificationId,
                n.UserId,
                n.NotificationTitle,
                n.NotificationMessage,
                n.NotificationType,
                n.RelatedId,
                n.IsRead,
                n.CreatedAt,
                CurrentStatus = currentStatus
            };
        });

        return Ok(result);
    }

    [HttpPatch("{notificationId:int}/read")]
    public async Task<IActionResult> MarkRead(int notificationId)
    {
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n => n.NotificationId == notificationId);

        if (notification == null)
        {
            return NotFound(new { message = "Notification not found." });
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await _context.SaveChangesAsync();
        }

        return Ok(new { message = "Marked as read.", notification.NotificationId, notification.IsRead });
    }

    [HttpPatch("user/{userId:int}/read-all")]
    public async Task<IActionResult> MarkAllRead(int userId)
    {
        var unread = await _context.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync();

        foreach (var notification in unread)
        {
            notification.IsRead = true;
        }

        if (unread.Count > 0)
        {
            await _context.SaveChangesAsync();
        }

        return Ok(new { message = "All notifications marked as read.", updatedCount = unread.Count });
    }

    [HttpDelete("{notificationId:int}")]
    public async Task<IActionResult> DeleteNotification(int notificationId)
    {
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n => n.NotificationId == notificationId);

        if (notification == null)
        {
            return NotFound(new { message = "Notification not found." });
        }

        _context.Notifications.Remove(notification);
        await _context.SaveChangesAsync();

        return Ok(new { message = "Notification deleted.", notificationId });
    }

    [HttpDelete("user/{userId:int}/clear-read")]
    public async Task<IActionResult> ClearReadNotifications(int userId)
    {
        var readItems = await _context.Notifications
            .Where(n => n.UserId == userId && n.IsRead)
            .ToListAsync();

        if (readItems.Count > 0)
        {
            _context.Notifications.RemoveRange(readItems);
            await _context.SaveChangesAsync();
        }

        return Ok(new { message = "Read notifications cleared.", deletedCount = readItems.Count });
    }
}

