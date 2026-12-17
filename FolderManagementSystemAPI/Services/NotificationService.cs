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

    /// <summary>Sends the same notification to every HOD user.</summary>
    public async Task NotifyHodUsersAsync(
        string title,
        string message,
        string type,
        int? relatedId = null)
    {
        var hodUserIds = await _context.Users
            .AsNoTracking()
            .Where(u => u.Role.RoleName == "HOD")
            .Select(u => u.UserId)
            .ToListAsync();

        foreach (var hodUserId in hodUserIds)
        {
            await CreateAsync(hodUserId, title, message, type, relatedId);
        }
    }
}
