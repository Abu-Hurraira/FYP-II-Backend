// Data shapes for the attendance sheet of an offered course.
namespace FolderManagementSystemAPI.DTOs;

/// <summary>The whole attendance sheet: class dates and one row per student.</summary>
public class AttendanceSheetDto
{
    public int OfferedCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string? AttendanceSheetPath { get; set; }
    public List<string> Dates { get; set; } = new();
    public List<AttendanceStudentRowDto> Students { get; set; } = new();
}

/// <summary>One student's row on the attendance sheet.</summary>
public class AttendanceStudentRowDto
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string AridNo { get; set; } = string.Empty;
    public List<AttendanceCellDto> Cells { get; set; } = new();
}

/// <summary>One attendance cell (a student on a date) and its status.</summary>
public class AttendanceCellDto
{
    public int? AttendanceId { get; set; }
    public string Date { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

/// <summary>Input: change one student's attendance on one date.</summary>
public class AttendanceCellUpdateDto
{
    public int StudentId { get; set; }
    public string Date { get; set; } = string.Empty;
    public string? Status { get; set; }
}

/// <summary>Input: save a batch of attendance changes.</summary>
public class UpdateAttendanceSheetDto
{
    public int TeacherUserId { get; set; }
    public List<AttendanceCellUpdateDto> Updates { get; set; } = new();
}

/// <summary>Result of importing an attendance file: counts, errors and the refreshed sheet.</summary>
public class AttendanceImportResultDto
{
    public string Message { get; set; } = string.Empty;
    public int UpsertedCount { get; set; }
    public int SkippedCount { get; set; }
    public int ErrorCount { get; set; }
    public List<string> Errors { get; set; } = new();
    public AttendanceSheetDto? Sheet { get; set; }
}
