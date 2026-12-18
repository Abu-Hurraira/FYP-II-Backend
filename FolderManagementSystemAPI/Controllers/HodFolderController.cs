// API for the HOD to review submitted course folders: view files, approve, reject (back to teacher with
// feedback) or unlock.
using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Models;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Controllers;

/// <summary>Endpoints under api/HodFolder/submitted/{offeredCourseId}.</summary>
[Route("api/[controller]")]
[ApiController]
public class HodFolderController : ControllerBase
{
    private readonly FolderManagementDbContext _context;
    private readonly IWebHostEnvironment _environment;
    private readonly NotificationService _notificationService;
    private readonly string _connectionString;

    /// <summary>Receives the database context, environment and notification service.</summary>
    public HodFolderController(
        FolderManagementDbContext context,
        IWebHostEnvironment environment,
        NotificationService notificationService)
    {
        _context = context;
        _environment = environment;
        _notificationService = notificationService;
        _connectionString = _context.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Database connection string not found.");
    }

    /// <summary>GET submitted/{id}: overview of a submitted folder (sections and progress).</summary>
    [HttpGet("submitted/{offeredCourseId:int}")]
    public async Task<ActionResult<CourseFolderOverviewDto>> GetSubmittedFolderOverview(int offeredCourseId)
    {
        var oc = await _context.OfferedCourses
            .Include(x => x.Course)
            .Include(x => x.Section)
            .Include(x => x.TeacherUser)
            .FirstOrDefaultAsync(x => x.OfferedCourseId == offeredCourseId);

        if (oc == null)
        {
            return NotFound(new { message = "Offered course not found." });
        }

        var folder = await GetCourseFolderInfoByOfferedCourseAsync(offeredCourseId);

        if (folder == null)
        {
            return NotFound(new { message = "Course folder has not been created yet." });
        }

        if (!IsReviewableStatus(folder.FolderStatus))
        {
            return BadRequest(new { message = "This folder is not awaiting HOD review." });
        }

        var dto = new CourseFolderOverviewDto
        {
            OfferedCourseId = offeredCourseId,
            CourseTitle = oc.Course.CourseTitle,
            SectionName = oc.Section.SectionName,
            TeacherName = oc.TeacherUser.FullName,
            IsCreated = true,
            IsLocked = IsFolderLocked(folder.FolderStatus),
            CourseFolderId = folder.CourseFolderId,
            RootFolderName = folder.RootFolderName,
            RootFolderPath = folder.RootFolderPath,
            FolderStatus = folder.FolderStatus
        };

        dto.Folders = await GetFolderItemsAsync(folder.CourseFolderId);
        ApplyOverviewProgress(dto);

        return Ok(dto);
    }

    /// <summary>
    /// GET submitted/{id}/folders/{dirId}/files: files inside one section of the submitted folder.
    /// </summary>
    [HttpGet("submitted/{offeredCourseId:int}/folders/{directoryId:int}/files")]
    public async Task<ActionResult<CourseFolderContentsDto>> GetSubmittedFolderFiles(
        int offeredCourseId,
        int directoryId)
    {
        var folder = await GetCourseFolderInfoByOfferedCourseAsync(offeredCourseId);

        if (folder == null || !IsReviewableStatus(folder.FolderStatus))
        {
            return BadRequest(new { message = "Submitted folder not found." });
        }

        var belongs = await DirectoryBelongsToFolderAsync(directoryId, folder.CourseFolderId);

        if (!belongs)
        {
            return NotFound(new { message = "Folder not found in this submission." });
        }

        return Ok(await GetFolderContentsAsync(directoryId));
    }

    /// <summary>POST submitted/{id}/approve: approves the folder and notifies the teacher.</summary>
    [HttpPost("submitted/{offeredCourseId:int}/approve")]
    public async Task<ActionResult<ReviewFolderResultDto>> ApproveFolder(
        int offeredCourseId,
        [FromBody] ReviewFolderSubmissionDto dto)
    {
        var authError = await EnsureHodAsync(dto.HodUserId);
        if (authError != null) return authError;

        var folder = await GetCourseFolderInfoByOfferedCourseAsync(offeredCourseId);
        if (folder == null)
        {
            return NotFound(new { message = "Course folder not found." });
        }

        if (!string.Equals(folder.FolderStatus, "Submitted", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "Only submitted folders can be approved." });
        }

        try
        {
            await UpdateFolderStatusAsync(folder.CourseFolderId, "Approved");
            await UpdateLatestSubmissionStatusAsync(
                folder.CourseFolderId,
                "Approved",
                string.IsNullOrWhiteSpace(dto.Feedback)
                    ? "Folder approved by HOD."
                    : dto.Feedback.Trim());
        }
        catch (SqlException)
        {
            return BadRequest(new { message = "Could not approve this folder. The folder status is not allowed by the database." });
        }

        await NotifyTeacherFolderReviewAsync(
            offeredCourseId,
            "Course folder approved",
            "Your submitted course folder was approved by the HOD. It stays locked for viewing.");

        return Ok(new ReviewFolderResultDto
        {
            Message = "Folder approved. It remains locked for the teacher.",
            FolderStatus = "Approved",
            SubmissionStatus = "Approved",
            IsLocked = true
        });
    }

    /// <summary>
    /// POST submitted/{id}/reject: moves the folder back to the teacher, saves the feedback as an issue and
    /// notifies the teacher.
    /// </summary>
    [HttpPost("submitted/{offeredCourseId:int}/reject")]
    public async Task<ActionResult<ReviewFolderResultDto>> RejectFolder(
        int offeredCourseId,
        [FromBody] ReviewFolderSubmissionDto dto)
    {
        var authError = await EnsureHodAsync(dto.HodUserId);
        if (authError != null) return authError;

        if (string.IsNullOrWhiteSpace(dto.Feedback))
        {
            return BadRequest(new { message = "Feedback is required when rejecting a folder." });
        }

        var folder = await GetCourseFolderInfoByOfferedCourseAsync(offeredCourseId);
        if (folder == null)
        {
            return NotFound(new { message = "Course folder not found." });
        }

        if (!string.Equals(folder.FolderStatus, "Submitted", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "Only submitted folders can be rejected." });
        }

        try
        {
            await MoveFolderBackToTeacherAsync(folder);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Could not return folder to teacher: {ex.Message}" });
        }

        await UpdateFolderStatusAndRootPathAsync(
            folder.CourseFolderId,
            "Rejected",
            $"src/Folders/{folder.RootFolderName}/MasterFolder");

        await UpdateLatestSubmissionStatusAsync(
            folder.CourseFolderId,
            "Rejected",
            dto.Feedback.Trim());

        await InsertSubmissionIssueAsync(folder.CourseFolderId, dto.Feedback.Trim());
        await NotifyTeacherFolderReviewAsync(
            offeredCourseId,
            "Course folder rejected",
            $"Your submitted course folder was rejected by the HOD. Reason: {dto.Feedback.Trim()}");

        return Ok(new ReviewFolderResultDto
        {
            Message = "Folder rejected and unlocked for teacher revision.",
            FolderStatus = "Rejected",
            SubmissionStatus = "Rejected",
            IsLocked = false
        });
    }

    /// <summary>
    /// POST submitted/{id}/unlock: moves the folder back to the teacher so they can edit and resubmit.
    /// </summary>
    [HttpPost("submitted/{offeredCourseId:int}/unlock")]
    public async Task<ActionResult<ReviewFolderResultDto>> UnlockFolder(
        int offeredCourseId,
        [FromBody] ReviewFolderSubmissionDto dto)
    {
        var authError = await EnsureHodAsync(dto.HodUserId);
        if (authError != null) return authError;

        var folder = await GetCourseFolderInfoByOfferedCourseAsync(offeredCourseId);
        if (folder == null)
        {
            return NotFound(new { message = "Course folder not found." });
        }

        if (!IsFolderLocked(folder.FolderStatus))
        {
            return BadRequest(new { message = "This folder is already unlocked." });
        }

        try
        {
            await MoveFolderBackToTeacherAsync(folder);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Could not unlock folder: {ex.Message}" });
        }

        var teacherRoot = $"src/Folders/{folder.RootFolderName}/MasterFolder";
        await UpdateFolderStatusAndRootPathAsync(folder.CourseFolderId, "Generated", teacherRoot);

        var remarks = string.IsNullOrWhiteSpace(dto.Feedback)
            ? "Folder unlocked by HOD for teacher revision."
            : dto.Feedback.Trim();

        // "Needs Revision" is the status the database allows for a folder sent back to the teacher.
        await UpdateLatestSubmissionStatusAsync(folder.CourseFolderId, "Needs Revision", remarks);

        return Ok(new ReviewFolderResultDto
        {
            Message = "Folder unlocked. Teacher can edit and resubmit.",
            FolderStatus = "Generated",
            SubmissionStatus = "Needs Revision",
            IsLocked = false
        });
    }

    /// <summary>Sends the teacher a notification about the folder review.</summary>
    private async Task NotifyTeacherFolderReviewAsync(int offeredCourseId, string title, string message)
    {
        var teacherUserId = await _context.OfferedCourses
            .AsNoTracking()
            .Where(oc => oc.OfferedCourseId == offeredCourseId)
            .Select(oc => oc.TeacherUserId)
            .FirstOrDefaultAsync();
        if (teacherUserId <= 0)
        {
            return;
        }

        await _notificationService.CreateAsync(
            teacherUserId,
            title,
            message,
            "CourseFolder",
            offeredCourseId);
    }

    /// <summary>
    /// Checks a HOD user ID was given and that user is a HOD (returns an error result otherwise).
    /// </summary>
    private async Task<ActionResult?> EnsureHodAsync(int hodUserId)
    {
        if (hodUserId <= 0)
        {
            return BadRequest(new { message = "HodUserId is required." });
        }

        var user = await _context.Users
            .Include(x => x.Role)
            .FirstOrDefaultAsync(x => x.UserId == hodUserId);

        if (user == null)
        {
            return NotFound(new { message = "HOD user not found." });
        }

        if (!string.Equals(user.Role?.RoleName, "HOD", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(user.Role?.RoleName, "Head of Department", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "Only HOD users can review folders." });
        }

        return null;
    }

    /// <summary>
    /// Moves the folder on disk from the submitted area back to the teacher's MasterFolder.
    /// </summary>
    private async Task MoveFolderBackToTeacherAsync(CourseFolderInfo folder)
    {
        var teacherRoot = $"src/Folders/{folder.RootFolderName}/MasterFolder";
        var currentRoot = folder.RootFolderPath;

        if (string.Equals(currentRoot, teacherRoot, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var oldAbsolute = GetAbsolutePath(currentRoot);
        var newAbsolute = GetAbsolutePath(teacherRoot);
        var newParent = Path.GetDirectoryName(newAbsolute);

        if (string.IsNullOrWhiteSpace(newParent))
        {
            throw new InvalidOperationException("Invalid teacher folder path.");
        }

        if (!Directory.Exists(oldAbsolute))
        {
            throw new InvalidOperationException($"Physical folder missing: {currentRoot}");
        }

        Directory.CreateDirectory(newParent);

        if (Directory.Exists(newAbsolute))
        {
            Directory.Delete(newAbsolute, true);
        }

        Directory.Move(oldAbsolute, newAbsolute);

        await RewritePathsAsync(folder.CourseFolderId, currentRoot, teacherRoot);
    }

    /// <summary>Updates stored directory/file paths after the folder root moved.</summary>
    private async Task RewritePathsAsync(int courseFolderId, string oldRootPath, string newRootPath)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            var updateFolder = new SqlCommand(@"
                UPDATE CourseFolders
                SET RootFolderPath = @NewRootPath
                WHERE CourseFolderID = @CourseFolderID;
            ", connection, (SqlTransaction)transaction);

            updateFolder.Parameters.AddWithValue("@NewRootPath", newRootPath);
            updateFolder.Parameters.AddWithValue("@CourseFolderID", courseFolderId);
            await updateFolder.ExecuteNonQueryAsync();

            var updateDirectories = new SqlCommand(@"
                UPDATE CourseFolderDirectories
                SET DirectoryPath = REPLACE(DirectoryPath, @OldRootPath, @NewRootPath)
                WHERE CourseFolderID = @CourseFolderID;
            ", connection, (SqlTransaction)transaction);

            updateDirectories.Parameters.AddWithValue("@OldRootPath", oldRootPath);
            updateDirectories.Parameters.AddWithValue("@NewRootPath", newRootPath);
            updateDirectories.Parameters.AddWithValue("@CourseFolderID", courseFolderId);
            await updateDirectories.ExecuteNonQueryAsync();

            var updateFiles = new SqlCommand(@"
                UPDATE CourseFolderFiles
                SET FilePath = REPLACE(FilePath, @OldRootPath, @NewRootPath)
                WHERE DirectoryID IN
                (
                    SELECT DirectoryID
                    FROM CourseFolderDirectories
                    WHERE CourseFolderID = @CourseFolderID
                );
            ", connection, (SqlTransaction)transaction);

            updateFiles.Parameters.AddWithValue("@OldRootPath", oldRootPath);
            updateFiles.Parameters.AddWithValue("@NewRootPath", newRootPath);
            updateFiles.Parameters.AddWithValue("@CourseFolderID", courseFolderId);
            await updateFiles.ExecuteNonQueryAsync();

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <summary>Sets the folder status.</summary>
    private async Task UpdateFolderStatusAsync(int courseFolderId, string status)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = new SqlCommand(@"
            UPDATE CourseFolders
            SET FolderStatus = @FolderStatus
            WHERE CourseFolderID = @CourseFolderID;
        ", connection);

        command.Parameters.AddWithValue("@FolderStatus", status);
        command.Parameters.AddWithValue("@CourseFolderID", courseFolderId);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Sets the folder status and its root path.</summary>
    private async Task UpdateFolderStatusAndRootPathAsync(int courseFolderId, string status, string rootPath)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = new SqlCommand(@"
            UPDATE CourseFolders
            SET FolderStatus = @FolderStatus,
                RootFolderPath = @RootFolderPath
            WHERE CourseFolderID = @CourseFolderID;
        ", connection);

        command.Parameters.AddWithValue("@FolderStatus", status);
        command.Parameters.AddWithValue("@RootFolderPath", rootPath);
        command.Parameters.AddWithValue("@CourseFolderID", courseFolderId);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Sets the status and remarks of the folder's latest submission.</summary>
    private async Task UpdateLatestSubmissionStatusAsync(int courseFolderId, string status, string remarks)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = new SqlCommand(@"
            UPDATE fs
            SET SubmissionStatus = @SubmissionStatus,
                Remarks = @Remarks
            FROM FolderSubmissions fs
            INNER JOIN (
                SELECT TOP 1 SubmissionID
                FROM FolderSubmissions
                WHERE CourseFolderID = @CourseFolderID
                ORDER BY SubmittedAt DESC, SubmissionID DESC
            ) latest ON latest.SubmissionID = fs.SubmissionID;
        ", connection);

        command.Parameters.AddWithValue("@SubmissionStatus", status);
        command.Parameters.AddWithValue("@Remarks", remarks);
        command.Parameters.AddWithValue("@CourseFolderID", courseFolderId);

        var updated = await command.ExecuteNonQueryAsync();
        if (updated > 0)
        {
            return;
        }

        var insert = new SqlCommand(@"
            INSERT INTO FolderSubmissions (CourseFolderID, SubmittedByUserID, SubmissionStatus, Remarks)
            SELECT CourseFolderID, CreatedByUserID, @SubmissionStatus, @Remarks
            FROM CourseFolders
            WHERE CourseFolderID = @CourseFolderID;
        ", connection);

        insert.Parameters.AddWithValue("@SubmissionStatus", status);
        insert.Parameters.AddWithValue("@Remarks", remarks);
        insert.Parameters.AddWithValue("@CourseFolderID", courseFolderId);
        await insert.ExecuteNonQueryAsync();
    }

    /// <summary>Saves a rejection issue (HOD feedback) for the folder.</summary>
    private async Task InsertSubmissionIssueAsync(int courseFolderId, string issueMessage)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = new SqlCommand(@"
            INSERT INTO FolderSubmissionIssues (SubmissionID, IssueMessage, IsResolved)
            SELECT TOP 1 SubmissionID, @IssueMessage, 0
            FROM FolderSubmissions
            WHERE CourseFolderID = @CourseFolderID
            ORDER BY SubmittedAt DESC, SubmissionID DESC;
        ", connection);

        command.Parameters.AddWithValue("@IssueMessage", issueMessage);
        command.Parameters.AddWithValue("@CourseFolderID", courseFolderId);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>True when the folder is Submitted or Approved.</summary>
    private static bool IsFolderLocked(string? status) =>
        string.Equals(status, "Submitted", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the HOD can view it (Submitted or Approved).</summary>
    private static bool IsReviewableStatus(string? status) =>
        string.Equals(status, "Submitted", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase);

    /// <summary>Turns a stored relative path into a full disk path.</summary>
    private string GetAbsolutePath(string relativePath)
        => FolderStoragePath.Resolve(_environment, relativePath);

    /// <summary>True when a directory belongs to the given course folder.</summary>
    private async Task<bool> DirectoryBelongsToFolderAsync(int directoryId, int courseFolderId)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = new SqlCommand(@"
            SELECT COUNT(1)
            FROM CourseFolderDirectories
            WHERE DirectoryID = @DirectoryID AND CourseFolderID = @CourseFolderID;
        ", connection);

        command.Parameters.AddWithValue("@DirectoryID", directoryId);
        command.Parameters.AddWithValue("@CourseFolderID", courseFolderId);

        return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
    }

    /// <summary>Contents of one folder directory: sub-folders and files.</summary>
    private async Task<CourseFolderContentsDto> GetFolderContentsAsync(int directoryId)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var metaCommand = new SqlCommand(@"
            SELECT
                d.DirectoryID,
                d.DirectoryName,
                d.ParentDirectoryID,
                COALESCE(t.TemplateCode, pt.TemplateCode) AS TemplateCode,
                COALESCE(d.TemplateItemID, p.TemplateItemID) AS TemplateItemID
            FROM CourseFolderDirectories d
            LEFT JOIN CourseFolderTemplateItems t ON t.TemplateItemID = d.TemplateItemID
            LEFT JOIN CourseFolderDirectories p ON p.DirectoryID = d.ParentDirectoryID
            LEFT JOIN CourseFolderTemplateItems pt ON pt.TemplateItemID = p.TemplateItemID
            WHERE d.DirectoryID = @DirectoryID;
        ", connection);
        metaCommand.Parameters.AddWithValue("@DirectoryID", directoryId);

        string directoryName = "";
        string templateCode = "";
        int templateItemId = 0;
        int? parentDirectoryId = null;

        await using (var reader = await metaCommand.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync())
            {
                return new CourseFolderContentsDto { DirectoryId = directoryId };
            }

            directoryName = Convert.ToString(reader["DirectoryName"]) ?? "";
            templateCode = Convert.ToString(reader["TemplateCode"]) ?? "";
            templateItemId = reader["TemplateItemID"] == DBNull.Value
                ? 0
                : Convert.ToInt32(reader["TemplateItemID"]);
            parentDirectoryId = reader["ParentDirectoryID"] == DBNull.Value
                ? null
                : Convert.ToInt32(reader["ParentDirectoryID"]);
        }

        var folders = new List<CourseFolderItemDto>();
        if (AssessmentFolderLayout.IsAssessmentTemplate(templateCode) && parentDirectoryId == null)
        {
            var childCommand = new SqlCommand(@"
                SELECT
                    d.DirectoryID,
                    d.DirectoryName,
                    d.DirectoryPath,
                    COUNT(CASE
                        WHEN f.FileID IS NULL THEN NULL
                        WHEN f.FileCategory LIKE '% Best Sample'
                          OR f.FileCategory LIKE '% Average Sample'
                          OR f.FileCategory LIKE '% Worst Sample'
                        THEN NULL
                        ELSE f.FileID
                    END) AS FileCount
                FROM CourseFolderDirectories d
                LEFT JOIN CourseFolderFiles f ON f.DirectoryID = d.DirectoryID
                WHERE d.ParentDirectoryID = @ParentDirectoryID
                  AND d.DirectoryName <> @StagingName
                GROUP BY d.DirectoryID, d.DirectoryName, d.DirectoryPath
                ORDER BY
                    CASE d.DirectoryName
                        WHEN 'Exams' THEN 1
                        WHEN 'Projects &Assignment' THEN 2
                        WHEN 'Quizes' THEN 3
                        ELSE 9
                    END,
                    d.DirectoryName;
            ", connection);
            childCommand.Parameters.AddWithValue("@ParentDirectoryID", directoryId);
            childCommand.Parameters.AddWithValue(
                "@StagingName",
                AssessmentFolderLayout.SampleStagingFolderName);

            await using var childReader = await childCommand.ExecuteReaderAsync();
            var sort = 1;
            while (await childReader.ReadAsync())
            {
                var name = Convert.ToString(childReader["DirectoryName"]) ?? "";
                if (name.StartsWith('_'))
                {
                    continue;
                }

                folders.Add(new CourseFolderItemDto
                {
                    DirectoryId = Convert.ToInt32(childReader["DirectoryID"]),
                    TemplateItemId = templateItemId,
                    TemplateCode = templateCode,
                    FolderItemName = name,
                    DirectoryName = name,
                    DirectoryPath = Convert.ToString(childReader["DirectoryPath"]) ?? "",
                    SortOrder = sort++,
                    FileCount = Convert.ToInt32(childReader["FileCount"]),
                    CanUpload = false,
                    UploadedFileCount = Convert.ToInt32(childReader["FileCount"])
                });
            }
        }

        var files = await GetFolderFilesAsync(directoryId);
        if (string.Equals(templateCode, "i", StringComparison.OrdinalIgnoreCase))
        {
            files = files
                .Where(f => !AssessmentFolderLayout.IsIndividualSampleCategory(f.FileCategory))
                .ToList();
        }

        return new CourseFolderContentsDto
        {
            DirectoryId = directoryId,
            DirectoryName = directoryName,
            TemplateCode = templateCode,
            Folders = folders,
            Files = files
        };
    }

    /// <summary>Files stored in one directory.</summary>
    private async Task<List<CourseFolderFileDto>> GetFolderFilesAsync(int directoryId)
    {
        var files = new List<CourseFolderFileDto>();

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = new SqlCommand(@"
            SELECT FileID, DirectoryID, FileName, FilePath, FileCategory, Remarks, UploadedAt
            FROM CourseFolderFiles
            WHERE DirectoryID = @DirectoryID
            ORDER BY UploadedAt DESC;
        ", connection);

        command.Parameters.AddWithValue("@DirectoryID", directoryId);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            files.Add(new CourseFolderFileDto
            {
                FileId = Convert.ToInt32(reader["FileID"]),
                DirectoryId = Convert.ToInt32(reader["DirectoryID"]),
                FileName = Convert.ToString(reader["FileName"]) ?? "",
                FilePath = Convert.ToString(reader["FilePath"]) ?? "",
                FileCategory = Convert.ToString(reader["FileCategory"]) ?? "",
                Remarks = reader["Remarks"] == DBNull.Value ? null : Convert.ToString(reader["Remarks"]),
                UploadedAt = Convert.ToDateTime(reader["UploadedAt"])
            });
        }

        return files;
    }

    /// <summary>The template sections of the folder with file counts and completion.</summary>
    private async Task<List<CourseFolderItemDto>> GetFolderItemsAsync(int courseFolderId)
    {
        var items = new List<CourseFolderItemDto>();
        var categoryRows = await GetCategoryCountsAsync(courseFolderId);
        var counts = Services.FolderProgressHelper.BuildCategoryCountLookup(categoryRows);

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = new SqlCommand(@"
            SELECT
                d.DirectoryID,
                d.TemplateItemID,
                t.TemplateCode,
                t.FolderItemName,
                t.SortOrder,
                d.DirectoryName,
                d.DirectoryPath,
                (
                    SELECT COUNT(*)
                    FROM CourseFolderFiles f
                    INNER JOIN CourseFolderDirectories fd ON fd.DirectoryID = f.DirectoryID
                    WHERE (fd.DirectoryID = d.DirectoryID
                       OR fd.ParentDirectoryID = d.DirectoryID)
                      -- hidden internal folder (raw sample uploads) is not part of the visible count
                      AND fd.DirectoryName <> @StagingName
                ) AS FileCount
            FROM CourseFolderDirectories d
            INNER JOIN CourseFolderTemplateItems t
                ON t.TemplateItemID = d.TemplateItemID
            WHERE d.CourseFolderID = @CourseFolderID
              AND d.ParentDirectoryID IS NULL
            ORDER BY t.SortOrder;
        ", connection);

        command.Parameters.AddWithValue("@CourseFolderID", courseFolderId);
        command.Parameters.AddWithValue("@StagingName", AssessmentFolderLayout.SampleStagingFolderName);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var templateCode = Convert.ToString(reader["TemplateCode"]) ?? "";
            if (Services.FolderAutoContentService.IsHiddenSubmitTemplate(templateCode))
            {
                continue;
            }

            var progress = Services.FolderProgressHelper.BuildFolderProgress(templateCode, counts);

            items.Add(new CourseFolderItemDto
            {
                DirectoryId = Convert.ToInt32(reader["DirectoryID"]),
                TemplateItemId = Convert.ToInt32(reader["TemplateItemID"]),
                TemplateCode = templateCode,
                FolderItemName = Convert.ToString(reader["FolderItemName"]) ?? "",
                SortOrder = Convert.ToInt32(reader["SortOrder"]),
                DirectoryName = Convert.ToString(reader["DirectoryName"]) ?? "",
                DirectoryPath = Convert.ToString(reader["DirectoryPath"]) ?? "",
                FileCount = Convert.ToInt32(reader["FileCount"]),
                CanUpload = false,
                RequiredFileCount = progress.RequiredFileCount,
                UploadedFileCount = progress.UploadedFileCount,
                IsComplete = progress.IsComplete,
                ProgressSummary = progress.ProgressSummary,
                CategoryProgress = progress.CategoryProgress
            });
        }

        return items;
    }

    /// <summary>Works out total required sections, completed ones and overall percent.</summary>
    private static void ApplyOverviewProgress(CourseFolderOverviewDto dto)
    {
        dto.TotalRequiredFolders = dto.Folders.Count;
        dto.CompletedFolderCount = dto.Folders.Count(x => x.IsComplete);
        dto.OverallProgressPercent = dto.TotalRequiredFolders == 0
            ? 0
            : (int)Math.Round(dto.CompletedFolderCount * 100m / dto.TotalRequiredFolders);
    }

    /// <summary>Counts files per template and category in the folder.</summary>
    private async Task<List<(string TemplateCode, string Category, int Count)>> GetCategoryCountsAsync(
        int courseFolderId)
    {
        var rows = new List<(string TemplateCode, string Category, int Count)>();

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = new SqlCommand(@"
            SELECT
                COALESCE(t.TemplateCode, pt.TemplateCode) AS TemplateCode,
                f.FileCategory,
                COUNT(f.FileID) AS FileCount
            FROM CourseFolderDirectories d
            LEFT JOIN CourseFolderTemplateItems t
                ON t.TemplateItemID = d.TemplateItemID
            LEFT JOIN CourseFolderDirectories p
                ON p.DirectoryID = d.ParentDirectoryID
            LEFT JOIN CourseFolderTemplateItems pt
                ON pt.TemplateItemID = p.TemplateItemID
            INNER JOIN CourseFolderFiles f
                ON f.DirectoryID = d.DirectoryID
            WHERE d.CourseFolderID = @CourseFolderID
              AND COALESCE(t.TemplateCode, pt.TemplateCode) IS NOT NULL
            GROUP BY COALESCE(t.TemplateCode, pt.TemplateCode), f.FileCategory;
        ", connection);

        command.Parameters.AddWithValue("@CourseFolderID", courseFolderId);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var category = reader["FileCategory"] == DBNull.Value
                ? ""
                : Convert.ToString(reader["FileCategory"]) ?? "";

            rows.Add((
                Convert.ToString(reader["TemplateCode"]) ?? "",
                category,
                Convert.ToInt32(reader["FileCount"])));
        }

        return rows;
    }

    /// <summary>Loads the folder info for an offered course.</summary>
    private async Task<CourseFolderInfo?> GetCourseFolderInfoByOfferedCourseAsync(int offeredCourseId)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var command = new SqlCommand(@"
            SELECT CourseFolderID, OfferedCourseID, RootFolderName, RootFolderPath, FolderStatus
            FROM CourseFolders
            WHERE OfferedCourseID = @OfferedCourseID;
        ", connection);

        command.Parameters.AddWithValue("@OfferedCourseID", offeredCourseId);

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new CourseFolderInfo
        {
            CourseFolderId = Convert.ToInt32(reader["CourseFolderID"]),
            OfferedCourseId = Convert.ToInt32(reader["OfferedCourseID"]),
            RootFolderName = Convert.ToString(reader["RootFolderName"]) ?? "",
            RootFolderPath = Convert.ToString(reader["RootFolderPath"]) ?? "",
            FolderStatus = Convert.ToString(reader["FolderStatus"]) ?? ""
        };
    }

    /// <summary>Basic info about a course folder (ID, root name/path, status).</summary>
    private sealed class CourseFolderInfo
    {
        public int CourseFolderId { get; set; }
        public int OfferedCourseId { get; set; }
        public string RootFolderName { get; set; } = string.Empty;
        public string RootFolderPath { get; set; } = string.Empty;
        public string FolderStatus { get; set; } = string.Empty;
    }
}
