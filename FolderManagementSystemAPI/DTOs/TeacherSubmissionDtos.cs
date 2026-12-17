// Data shapes for course folders: folder overview, contents, uploads and submission to the HOD.
namespace FolderManagementSystemAPI.DTOs;

/// <summary>Required vs uploaded file count of a folder category.</summary>
public class FolderCategoryProgressDto
{
    public string Category { get; set; } = string.Empty;
    public int Required { get; set; }
    public int Uploaded { get; set; }
}

/// <summary>A course card on the teacher's folder submission screen.</summary>
public class TeacherSubmissionCourseDto
{
    public int OfferedCourseId { get; set; }
    public int CourseId { get; set; }
    public int ProgramId { get; set; }
    public string ProgramName { get; set; } = string.Empty;
    public string ProgramCode { get; set; } = string.Empty;
    public string SessionTitle { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public bool IsMasterFolderCreated { get; set; }
    public string? FolderStatus { get; set; }
    public bool IsLocked { get; set; }
    public int OverallProgressPercent { get; set; }
    public string ProgressSummary { get; set; } = string.Empty;
}

/// <summary>Overview of a course folder (status, review, progress).</summary>
public class CourseFolderOverviewDto
{
    public int OfferedCourseId { get; set; }
    public int ProgramCourseId { get; set; }
    public int? CourseFolderId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public string? RootFolderName { get; set; }
    public string? RootFolderPath { get; set; }
    public string FolderStatus { get; set; } = "Not Created";
    public string ReviewStatus { get; set; } = "";
    public bool IsCreated { get; set; }
    public bool IsDraft { get; set; }
    public bool IsLocked { get; set; }
    public TeacherPermissionFlagsDto Permissions { get; set; } = new();
    public List<CourseFolderItemDto> Folders { get; set; } = new();
    public int CompletedFolderCount { get; set; }
    public int TotalRequiredFolders { get; set; }
    public int OverallProgressPercent { get; set; }
    public List<string> MissingPreview { get; set; } = new();
}

/// <summary>One sub-folder of a course folder with upload rules and file counts.</summary>
public class CourseFolderItemDto
{
    public int DirectoryId { get; set; }
    public int TemplateItemId { get; set; }
    public string TemplateCode { get; set; } = string.Empty;
    public string FolderItemName { get; set; } = string.Empty;
    public string DirectoryName { get; set; } = string.Empty;
    public string DirectoryPath { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public int FileCount { get; set; }
    public bool CanUpload { get; set; } = true;
    public List<string> AllowedFileCategories { get; set; } = new();
    public int RequiredFileCount { get; set; }
    public int UploadedFileCount { get; set; }
    public bool IsComplete { get; set; }
    public string ProgressSummary { get; set; } = string.Empty;
    public List<FolderCategoryProgressDto> CategoryProgress { get; set; } = new();
    public bool IsCustom { get; set; }
    public bool IsAutoManaged { get; set; }
}

/// <summary>Input: create a custom sub-folder.</summary>
public class CreateCustomFolderDto
{
    public int TeacherUserId { get; set; }
    public string FolderName { get; set; } = string.Empty;
}

/// <summary>One file in a course folder.</summary>
public class CourseFolderFileDto
{
    public int FileId { get; set; }
    public int DirectoryId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string FileCategory { get; set; } = string.Empty;
    public string? Remarks { get; set; }
    public string? ContentPreview { get; set; }
    public DateTime UploadedAt { get; set; }
}

/// <summary>Contents of one folder: sub-folders and files.</summary>
public class CourseFolderContentsDto
{
    public int DirectoryId { get; set; }
    public string DirectoryName { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public List<CourseFolderItemDto> Folders { get; set; } = new();
    public List<CourseFolderFileDto> Files { get; set; } = new();
}

/// <summary>Result of uploading a file into a folder.</summary>
public class FolderUploadResultDto
{
    public string Message { get; set; } = string.Empty;
    public int DirectoryId { get; set; }
    public int FileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FileCategory { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
}

/// <summary>Whether the folder can be submitted, and which required files are missing.</summary>
public class FolderValidationResultDto
{
    public bool CanSubmit { get; set; }
    public List<string> MissingFiles { get; set; } = new();
}

/// <summary>Result of submitting a folder to the HOD.</summary>
public class SubmitFolderResultDto
{
    public bool Submitted { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? SubmittedFolderPath { get; set; }
    public List<string> MissingFiles { get; set; } = new();
}
