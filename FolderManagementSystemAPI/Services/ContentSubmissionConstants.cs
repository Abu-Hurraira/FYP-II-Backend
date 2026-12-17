// Fixed codes and status names used by the teacher-to-HOD content review workflow.
 namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Codes of the content types a teacher submits for review (CLOs, weekly content, mappings, exam papers).
/// </summary>
public static class ContentSubmissionTypeCodes
{
    public const string Clos = "CLOs";
    public const string WeeklyContent = "WeeklyContent";
    public const string CloPloMapping = "CloPloMapping";
    public const string CloTaskMapping = "CloTaskMapping";
    public const string CourseFolder = "CourseFolder";
    public const string MidExam = "MidExam";
    public const string FinalExam = "FinalExam";

    public static bool IsExam(string? code) => code is MidExam or FinalExam;

    /// <summary>Assessment type name ("Mid" / "Final") for an exam paper content type.</summary>
    public static string? ExamAssessmentTypeName(string? code) => code switch
    {
        MidExam => "Mid",
        FinalExam => "Final",
        _ => null
    };

    /// <summary>
    /// The exam content code for an assessment type: "Mid" -> MidExam, "Final" -> FinalExam, others -> null.
    /// </summary>
    public static string? ExamCodeForAssessmentType(string? typeName) =>
        string.Equals(typeName, "Mid", StringComparison.OrdinalIgnoreCase) ? MidExam
        : string.Equals(typeName, "Final", StringComparison.OrdinalIgnoreCase) ? FinalExam
        : null;
}

/// <summary>Status of a content item: Draft, PendingReview, Approved or Rejected.</summary>
public static class ContentStatuses
{
    public const string Draft = "Draft";
    public const string PendingReview = "PendingReview";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

/// <summary>Status of a whole submission: Submitted, Approved or Rejected.</summary>
public static class SubmissionStatuses
{
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}
