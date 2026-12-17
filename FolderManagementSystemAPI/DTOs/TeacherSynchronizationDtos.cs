// Data shapes for teacher synchronization: comparing weekly topic coverage across sections of one course.
namespace FolderManagementSystemAPI.DTOs;

/// <summary>The synchronization view: teachers, coverage matrix, common topics and gaps.</summary>
public class TeacherSynchronizationDto
{
    public int CurrentOfferedCourseId { get; set; }
    public int ProgramCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string CurrentTeacherName { get; set; } = string.Empty;
    public string CurrentSectionName { get; set; } = string.Empty;
    public List<SyncTeacherColumnDto> Teachers { get; set; } = new();
    public List<SyncMatrixRowDto> Matrix { get; set; } = new();
    public List<SyncCommonTopicDto> CommonTopics { get; set; } = new();
    public List<SyncGapTopicDto> GapTopics { get; set; } = new();
}

/// <summary>One teacher/section column in the synchronization matrix.</summary>
public class SyncTeacherColumnDto
{
    public int OfferedCourseId { get; set; }
    public int TeacherUserId { get; set; }
    public string TeacherName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string ColumnLabel { get; set; } = string.Empty;
}

/// <summary>One topic row with each teacher's coverage.</summary>
public class SyncMatrixRowDto
{
    public int TopicId { get; set; }
    public int? WeekNo { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public List<SyncTopicStatusDto> Statuses { get; set; } = new();
}

/// <summary>Whether one teacher has covered one topic.</summary>
public class SyncTopicStatusDto
{
    public int OfferedCourseId { get; set; }
    public int TeacherUserId { get; set; }
    public string TeacherName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
}

/// <summary>A topic covered by all sections.</summary>
public class SyncCommonTopicDto
{
    public int TopicId { get; set; }
    public int? WeekNo { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = "COMMON";
}

/// <summary>A topic some sections have not covered yet.</summary>
public class SyncGapTopicDto
{
    public int TopicId { get; set; }
    public int? WeekNo { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public string MissingInTeacher { get; set; } = string.Empty;
    public string MissingInSection { get; set; } = string.Empty;
    public int CoveredByCount { get; set; }
    public string GapLevel { get; set; } = string.Empty;
    public List<string> CoveredByTeachers { get; set; } = new();
}
