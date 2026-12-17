// Data shapes for teacher screens: course cards, course menu and weekly content.
namespace FolderManagementSystemAPI.DTOs;

/// <summary>A course card on the teacher dashboard.</summary>
public class TeacherCourseCardDto
{
    public int OfferedCourseId { get; set; }
    public int CourseId { get; set; }
    public int ProgramCourseId { get; set; }
    public int ProgramId { get; set; }
    public string ProgramName { get; set; } = string.Empty;
    public string ProgramCode { get; set; } = string.Empty;
    public string SessionTitle { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public bool HasWeeklyContent { get; set; }
    public decimal? WeeklyProgressPercentage { get; set; }
}

/// <summary>Completed vs total count for one assessment type.</summary>
public class AssessmentTypeProgressDto
{
    public string TypeName { get; set; } = string.Empty;
    public int CompletedCount { get; set; }
    public int TotalCount { get; set; }
}

/// <summary>CLO progress badge of a course (approved and completed counts).</summary>
public class CloProgressDto
{
    public int TotalCount { get; set; }
    public int ApprovedCount { get; set; }
    public int CompletedCount { get; set; }
    public string Badge { get; set; } = string.Empty;
    public bool IsComplete { get; set; }
}

/// <summary>The teacher's course menu: permissions, assessment and CLO progress.</summary>
public class TeacherCourseMenuDto
{
    public int OfferedCourseId { get; set; }
    public int CourseId { get; set; }
    public int ProgramCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public TeacherPermissionFlagsDto Permissions { get; set; } = new();
    public List<AssessmentTypeProgressDto> AssessmentProgress { get; set; } = new();
    public CloProgressDto? CloProgress { get; set; }
}

/// <summary>Weekly content of a course: weeks, topics, progress and permissions.</summary>
public class WeeklyContentDto
{
    public int OfferedCourseId { get; set; }
    public int ProgramCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public bool HasWeeklyContent { get; set; }
    public decimal? ProgressPercentage { get; set; }
    public TeacherPermissionFlagsDto Permissions { get; set; } = new();
    public List<ContentTypeStatusDto> ContentStatuses { get; set; } = new();
    public List<WeeklyTopicDto> Weeks { get; set; } = new();
}

/// <summary>One weekly topic (with children and CLO codes) and whether it is completed.</summary>
public class WeeklyTopicDto
{
    public int TopicId { get; set; }
    public int ProgramCourseId { get; set; }
    public int? ParentTopicId { get; set; }
    public int? WeekNo { get; set; }
    public string TopicTitle { get; set; } = string.Empty;
    public string? TopicDescription { get; set; }
    public int? DisplayOrder { get; set; }
    public bool IsCompleted { get; set; }
    public string? ContentStatus { get; set; }
    public List<WeeklyTopicDto> Children { get; set; } = new();
    public List<string> CloCodes { get; set; } = new();
}

/// <summary>Input: add a weekly topic or sub-topic.</summary>
public class AddWeeklyTopicDto
{
    public int TeacherUserId { get; set; }
    public int WeekNo { get; set; }
    public int? ParentTopicId { get; set; }
    public string TopicTitle { get; set; } = string.Empty;
    public string? TopicDescription { get; set; }
    public int? DisplayOrder { get; set; }
    public List<string>? CloCodes { get; set; }
}

/// <summary>Input: mark a topic completed or not.</summary>
public class UpdateTopicProgressDto
{
    public int TeacherUserId { get; set; }
    public bool IsCompleted { get; set; }
}

/// <summary>Result of uploading weekly content from Excel/Word.</summary>
public class UploadWeeklyContentResultDto
{
    public string Message { get; set; } = string.Empty;
    public int FileId { get; set; }
    public int CreatedTopics { get; set; }
    public int ExistingTopics { get; set; }
    public int MappedClos { get; set; }
    public List<string> Errors { get; set; } = new();
}

/// <summary>An earlier session whose weekly topics can be copied.</summary>
public class WeeklyTopicLoadSchemeDto
{
    public int SessionId { get; set; }
    public string SchemeLabel { get; set; } = string.Empty;
    public string? AcademicYear { get; set; }
    public DateTime? StartDate { get; set; }
    public int TopicCount { get; set; }
    public int WeekCount { get; set; }
}

/// <summary>One topic from an earlier session that can be copied.</summary>
public class WeeklyTopicLoadItemDto
{
    public int TopicId { get; set; }
    public int? WeekNo { get; set; }
    public string TopicTitle { get; set; } = string.Empty;
    public string? TopicDescription { get; set; }
    public int ChildCount { get; set; }
    public List<string> CloCodes { get; set; } = new();
    public bool AlreadyInCurrent { get; set; }
}

/// <summary>The copyable topics of one earlier session.</summary>
public class WeeklyTopicLoadSchemeDetailDto
{
    public int SessionId { get; set; }
    public string SchemeLabel { get; set; } = string.Empty;
    public List<WeeklyTopicLoadItemDto> Items { get; set; } = new();
}

/// <summary>Input: copy chosen topics from an earlier session.</summary>
public class ApplyWeeklyTopicsFromSchemeDto
{
    public int TeacherUserId { get; set; }
    public int SourceSessionId { get; set; }
    public List<int> TopicIds { get; set; } = new();
}

/// <summary>Result of copying weekly topics.</summary>
public class ApplyWeeklyTopicsFromSchemeResultDto
{
    public int CreatedCount { get; set; }
    public int AlreadyExistCount { get; set; }
    public int MappedCloCount { get; set; }
    public string Message { get; set; } = string.Empty;
}
