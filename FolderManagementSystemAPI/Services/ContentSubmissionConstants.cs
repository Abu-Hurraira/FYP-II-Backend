 namespace FolderManagementSystemAPI.Services;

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

    public static string? ExamCodeForAssessmentType(string? typeName) =>
        string.Equals(typeName, "Mid", StringComparison.OrdinalIgnoreCase) ? MidExam
        : string.Equals(typeName, "Final", StringComparison.OrdinalIgnoreCase) ? FinalExam
        : null;
}

public static class ContentStatuses
{
    public const string Draft = "Draft";
    public const string PendingReview = "PendingReview";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

public static class SubmissionStatuses
{
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}
