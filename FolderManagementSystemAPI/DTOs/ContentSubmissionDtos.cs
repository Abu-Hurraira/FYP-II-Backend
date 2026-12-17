// Data shapes for submitting teacher content (CLOs, weekly content, mappings, exams) to the HOD and reviewing
// it.
namespace FolderManagementSystemAPI.DTOs;

/// <summary>
/// Review status of one content type for a course (draft/pending/approved, feedback, can submit/edit).
/// </summary>
public class ContentTypeStatusDto
{
    public string ContentTypeCode { get; set; } = string.Empty;
    public string ContentTypeName { get; set; } = string.Empty;
    public string ContentStatus { get; set; } = "NotStarted";
    public int? SubmissionId { get; set; }
    public string? SubmissionStatus { get; set; }
    public string? HodFeedback { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public int ItemCount { get; set; }
    public int SubmittableCount { get; set; }
    public bool CanSubmit { get; set; }
    public bool CanEdit { get; set; }
    public bool IsVisibleToAllTeachers { get; set; }
    public bool PrerequisiteMet { get; set; } = true;
    public string? BlockedReason { get; set; }
}

/// <summary>Input: submit one content type for HOD review.</summary>
public class SubmitContentForReviewDto
{
    public int TeacherUserId { get; set; }
    public string ContentTypeCode { get; set; } = string.Empty;
    public int? SessionId { get; set; }
    public int? OfferedCourseId { get; set; }
}

/// <summary>Result of a content submission.</summary>
public class SubmitContentResultDto
{
    public string Message { get; set; } = string.Empty;
    public int SubmissionId { get; set; }
    public int ItemsSubmitted { get; set; }
    public ContentTypeStatusDto Status { get; set; } = new();
}

/// <summary>One item in the HOD's review queue.</summary>
public class HodContentReviewItemDto
{
    public int SubmissionId { get; set; }
    public int ProgramCourseId { get; set; }
    public int SessionId { get; set; }
    public string SessionTitle { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public int ProgramId { get; set; }
    public string ProgramName { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string ContentTypeCode { get; set; } = string.Empty;
    public string ContentTypeName { get; set; } = string.Empty;
    public string SubmittedByName { get; set; } = string.Empty;
    public DateTime SubmittedAt { get; set; }
    public int VersionNo { get; set; }
    public int ItemCount { get; set; }
}

/// <summary>
/// Everything the HOD sees when opening a submission (CLOs, weeks, matrices, exam papers).
/// </summary>
public class HodContentSubmissionDetailDto : HodContentReviewItemDto
{
    public List<CloDto> Clos { get; set; } = new();
    public List<WeeklyTopicDto> Weeks { get; set; } = new();
    public CloPloMatrixDto? CloPloMatrix { get; set; }
    public CloTaskMatrixDto? CloTaskMatrix { get; set; }
    /// <summary>Mid / Final exam paper(s) submitted for HOD review.</summary>
    public List<ExamPaperReviewDto> Exams { get; set; } = new();
}

/// <summary>Input: HOD approves or rejects a submission with feedback.</summary>
public class ReviewContentSubmissionDto
{
    public int HodUserId { get; set; }
    public string? HodFeedback { get; set; }
}

/// <summary>Result of an HOD review.</summary>
public class ReviewContentResultDto
{
    public string Message { get; set; } = string.Empty;
    public int SubmissionId { get; set; }
    public string SubmissionStatus { get; set; } = string.Empty;
}

/// <summary>An exam paper shown to the HOD for review.</summary>
public class ExamPaperReviewDto
{
    public int AssessmentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal? TotalMarks { get; set; }
    public List<ExamPaperQuestionReviewDto> Questions { get; set; } = new();
}

/// <summary>One question of an exam paper under review.</summary>
public class ExamPaperQuestionReviewDto
{
    public string QuestionNo { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public decimal? Marks { get; set; }
    public List<string> CloCodes { get; set; } = new();
}
