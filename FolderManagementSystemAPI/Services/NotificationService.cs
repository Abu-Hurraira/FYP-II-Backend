using FolderManagementSystemAPI.Models;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models.TeacherScaffold;

namespace FolderManagementSystemAPI.Services;

/// <summary>Creates in-app notifications for users (shown under the bell icon).</summary>
public class NotificationService
{
    private readonly FolderManagementDbContext _context;

    /// <summary>Keeps the database context.</summary>
    public NotificationService(FolderManagementDbContext context)
    {
        _context = context;
    }

    /// <summary>Saves one notification for one user and returns it.</summary>
    public async Task<Notification> CreateAsync(
        int userId,
        string title,
        string message,
        string type,
        int? relatedId = null)
    {
        var normalizedType = string.IsNullOrWhiteSpace(type) ? null : type.Trim();
        var normalizedTitle = title?.Trim() ?? string.Empty;
        var normalizedMessage = message?.Trim() ?? string.Empty;

        // Unique index UQ_Notifications_User_Related_Type — refresh existing row on re-save.
        Notification? existing = null;
        if (relatedId.HasValue && normalizedType != null)
        {
            existing = await _context.Notifications
                .FirstOrDefaultAsync(n =>
                    n.UserId == userId
                    && n.RelatedId == relatedId
                    && n.NotificationType == normalizedType);
        }

        if (existing != null)
        {
            existing.NotificationTitle = normalizedTitle;
            existing.NotificationMessage = normalizedMessage;
            existing.IsRead = false;
            existing.CreatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return existing;
        }

        var notification = new Notification
        {
            UserId = userId,
            NotificationTitle = normalizedTitle,
            NotificationMessage = normalizedMessage,
            NotificationType = normalizedType,
            RelatedId = relatedId,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync();
        return notification;
    }

    /// <summary>Sends a notification to the HOD of one program (nobody when the program has no HOD).</summary>
    public async Task NotifyProgramHodAsync(
        int programId,
        string title,
        string message,
        string type,
        int? relatedId = null)
    {
        var hodUserId = await _context.AcademicPrograms
            .AsNoTracking()
            .Where(p => p.ProgramId == programId)
            .Select(p => p.HodUserId)
            .FirstOrDefaultAsync();

        if (hodUserId != null)
        {
            await CreateAsync(hodUserId.Value, title, message, type, relatedId);
        }
    }
}
