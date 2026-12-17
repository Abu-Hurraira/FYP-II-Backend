// Data shapes sent to and returned by the Assessments API: papers, questions, their CLO mappings, linked files
// and "load from earlier session".
namespace FolderManagementSystemAPI.DTOs;

/// <summary>
/// One assessment in a course's assessment list (type, number, marks, question count, setup and approval
/// status).
/// </summary>
public class AssessmentListItemDto
{
    /// <summary>Mid / Final only: HOD review state of the exam paper (Draft, PendingReview, Approved, Rejected).</summary>
    public string? ContentStatus { get; set; }
    public int AssessmentId { get; set; }
    public int OfferedCourseId { get; set; }
    public int AssessmentTypeId { get; set; }
    public string AssessmentTypeName { get; set; } = string.Empty;
    public int? AssessmentNo { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? DueDate { get; set; }
    public decimal? TotalMarks { get; set; }
    public int QuestionCount { get; set; }
    public bool IsEmpty { get; set; }
    /// <summary>True after the teacher completes setup; unlocks the section mark sheet.</summary>
    public bool IsSetupComplete { get; set; }
    /// <summary>True for the default required slots (8 quizzes / 4 assignments / 1 mid / 1 final).</summary>
    public bool IsRequired { get; set; }
    /// <summary>True if student marks have been entered/saved for this assessment.</summary>
    public bool HasMarks { get; set; }
    /// <summary>True if a solution file is uploaded for this assessment.</summary>
    public bool HasSolution { get; set; }
    /// <summary>True if sample files (e.g. best, average, worst, pack) are uploaded.</summary>
    public bool HasSamples { get; set; }
    /// <summary>True when questions are set up, marks entered, and samples & solution uploaded.</summary>
    public bool IsComplete { get; set; }
    /// <summary>Current lifecycle status: Empty, Upload samples and solution, Set up, Ready to enter marks, Complete.</summary>
    public string Status { get; set; } = string.Empty;
    /// <summary>Distinct CLO codes mapped via any question on this assessment.</summary>
    public List<string> CloCodes { get; set; } = new();
}

/// <summary>
/// A CLO mapped to a question: coverage % of the CLO's bucket for this assessment type, plus the CLO-Task
/// design share.
/// </summary>
public class AssessmentQuestionCloDto
{
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
    /// <summary>Question coverage of this assessment-type bucket for the CLO (0–100).</summary>
    public decimal Percentage { get; set; }
    /// <summary>CLO and Task design share for this assessment type (e.g. Quiz = 30% of CLO).</summary>
    public decimal DesignSharePercent { get; set; }
    /// <summary>Effective CLO contribution = Percentage × DesignSharePercent / 100.</summary>
    public decimal EffectiveCloPercent { get; set; }
}

/// <summary>Input: a CLO and coverage % to map to a question.</summary>
public class AssessmentQuestionCloInputDto
{
    public int CloId { get; set; }
    /// <summary>0–100 of the assessment-type share for this CLO.</summary>
    public decimal Percentage { get; set; }
}

/// <summary>
/// One question (or sub-part) with marks and its CLO mappings; Parts holds its sub-questions.
/// </summary>
public class AssessmentQuestionDto
{
    public int QuestionId { get; set; }
    public int? ParentQuestionId { get; set; }
    public string QuestionNo { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public decimal? Marks { get; set; }
    public List<int> CloIds { get; set; } = new();
    public List<string> CloCodes { get; set; } = new();
    public List<AssessmentQuestionCloDto> CloMappings { get; set; } = new();
    public List<AssessmentQuestionDto> Parts { get; set; } = new();
}

/// <summary>
/// Full assessment detail: questions plus the linked question paper, solution and best/average/worst sample
/// files.
/// </summary>
public class AssessmentDetailDto : AssessmentListItemDto
{
    public List<AssessmentQuestionDto> Questions { get; set; } = new();
    public AssessmentLinkedFileDto? QuestionPaperFile { get; set; }
    public AssessmentLinkedFileDto? SolutionFile { get; set; }
    public AssessmentLinkedFileDto? BestSampleFile { get; set; }
    public AssessmentLinkedFileDto? AverageSampleFile { get; set; }
    public AssessmentLinkedFileDto? WorstSampleFile { get; set; }
    public int SampleUploadCount { get; set; }
}

/// <summary>
/// A course folder file linked to an assessment, with its purpose and download link.
/// </summary>
public class AssessmentLinkedFileDto
{
    public int AssessmentFileId { get; set; }
    public int FileId { get; set; }
    public string FilePurpose { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FileCategory { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
}

/// <summary>Input: one question when creating an assessment together with its questions.</summary>
public class CreateAssessmentQuestionDto
{
    public string QuestionNo { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public decimal? Marks { get; set; }
    public List<int> CloIds { get; set; } = new();
    public List<AssessmentQuestionCloInputDto> CloMappings { get; set; } = new();
}

/// <summary>
/// Input: add a question (or sub-part when ParentQuestionId is set) to an assessment.
/// </summary>
public class AddAssessmentQuestionDto
{
    public int TeacherUserId { get; set; }
    public int? ParentQuestionId { get; set; }
    public string QuestionNo { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public decimal? Marks { get; set; }
    public List<int> CloIds { get; set; } = new();
    public List<AssessmentQuestionCloInputDto> CloMappings { get; set; } = new();
}

/// <summary>Input: edit a question's number, text, marks and CLO mappings.</summary>
public class UpdateAssessmentQuestionDto
{
    public int TeacherUserId { get; set; }
    public string QuestionNo { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public decimal? Marks { get; set; }
    public List<int> CloIds { get; set; } = new();
    public List<AssessmentQuestionCloInputDto> CloMappings { get; set; } = new();
}

/// <summary>
/// Input: create a new assessment (type, number, title, due date, total marks, optional questions).
/// </summary>
public class CreateAssessmentDto
{
    public int TeacherUserId { get; set; }
    public int OfferedCourseId { get; set; }
    public string AssessmentTypeName { get; set; } = "Assignment";
    public int? AssessmentNo { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? DueDate { get; set; }
    public decimal? TotalMarks { get; set; }
    public List<CreateAssessmentQuestionDto> Questions { get; set; } = new();
}

/// <summary>Input: edit an assessment's title, due date and total marks.</summary>
public class UpdateAssessmentMetaDto
{
    public int TeacherUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? DueDate { get; set; }
    public decimal TotalMarks { get; set; }
}

/// <summary>
/// Input: mark an assessment's setup as complete (locks the paper design for marks entry).
/// </summary>
public class CompleteAssessmentSetupDto
{
    public int TeacherUserId { get; set; }
}

/// <summary>
/// A CLO that can be mapped on this assessment type, with its design share and how much coverage is
/// used/remaining.
/// </summary>
public class AssessmentAvailableCloDto
{
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
    public string CloDescription { get; set; } = string.Empty;
    /// <summary>Approved CLO and Task share for the requested assessment type.</summary>
    public decimal DesignSharePercent { get; set; }
    /// <summary>Local coverage already used across this type's questions (0–100 of the type share).</summary>
    public decimal UsedLocalPercent { get; set; }
    /// <summary>Remaining local coverage for this type (100 − UsedLocalPercent).</summary>
    public decimal RemainingLocalPercent { get; set; }
}

/// <summary>
/// Result of uploading a file to an assessment: message plus the refreshed assessment.
/// </summary>
public class AssessmentFileUploadResultDto
{
    public string Message { get; set; } = string.Empty;
    public AssessmentDetailDto Assessment { get; set; } = null!;
}

/// <summary>An earlier session whose assessments can be copied into the current course.</summary>
public class AssessmentLoadSchemeDto
{
    public int SessionId { get; set; }
    public string SchemeLabel { get; set; } = string.Empty;
    public string? AcademicYear { get; set; }
    public DateTime? StartDate { get; set; }
    public int AssessmentCount { get; set; }
}

/// <summary>
/// One assessment from an earlier session that can be copied, and whether it already exists now.
/// </summary>
public class AssessmentLoadItemDto
{
    public int AssessmentId { get; set; }
    public int? AssessmentNo { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal? TotalMarks { get; set; }
    public int QuestionCount { get; set; }
    public string SectionName { get; set; } = string.Empty;
    public List<string> CloCodes { get; set; } = new();
    public bool AlreadyInCurrent { get; set; }
}

/// <summary>The copyable assessments of one type from one earlier session.</summary>
public class AssessmentLoadSchemeDetailDto
{
    public int SessionId { get; set; }
    public string SchemeLabel { get; set; } = string.Empty;
    public string AssessmentTypeName { get; set; } = string.Empty;
    public List<AssessmentLoadItemDto> Items { get; set; } = new();
}

/// <summary>Input: copy the chosen assessments from an earlier session into this course.</summary>
public class ApplyAssessmentsFromSchemeDto
{
    public int TeacherUserId { get; set; }
    public int SourceSessionId { get; set; }
    public string AssessmentTypeName { get; set; } = string.Empty;
    public List<int> AssessmentIds { get; set; } = new();
}

/// <summary>
/// Result of copying assessments: counts of created, filled, skipped and CLO mappings carried over.
/// </summary>
public class ApplyAssessmentsFromSchemeResultDto
{
    public int CreatedCount { get; set; }
    public int FilledCount { get; set; }
    public int SkippedCount { get; set; }
    public int MappedCloCount { get; set; }
    public int UnmappedCloSkipped { get; set; }
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// Assessment summary of a course: CLO design shares vs covered/remaining % per task type.
/// </summary>
public class AssessmentSummaryDto
{
    public int ProgramCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public string ContentStatus { get; set; } = string.Empty;
    public List<string> Warnings { get; set; } = new();
    public List<AssessmentSummaryCloDto> Clos { get; set; } = new();
    public List<string> CloCodes { get; set; } = new();
    public List<AssessmentSummaryRowDto> Rows { get; set; } = new();
}

/// <summary>
/// Questions read automatically from an uploaded question paper (Word), for the teacher to confirm.
/// </summary>
public class ParsedQuestionPaperDto
{
    public string Message { get; set; } = string.Empty;
    public List<ParsedQuestionDraftDto> Questions { get; set; } = new();
}

/// <summary>One draft question read from a question paper file.</summary>
public class ParsedQuestionDraftDto
{
    public string QuestionNo { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public decimal? Marks { get; set; }
    public List<AssessmentQuestionCloDto> CloMappings { get; set; } = new();
    public List<ParsedQuestionDraftDto> Parts { get; set; } = new();
}

/// <summary>A CLO column in the assessment summary.</summary>
public class AssessmentSummaryCloDto
{
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
}

/// <summary>
/// One task-type row in the assessment summary with design, completed and remaining % per CLO.
/// </summary>
public class AssessmentSummaryRowDto
{
    public string TaskName { get; set; } = string.Empty;
    public int AssessmentTypeId { get; set; }
    public Dictionary<string, decimal> DesignShares { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, decimal> CompletedLocal { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, decimal> CompletedTotals { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, decimal> RemainingLocal { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, decimal> RemainingTotals { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
