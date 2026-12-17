namespace FolderManagementSystemAPI.Services;

/// <summary>
/// The built-in task codes a teacher can give a grader (attendance, marks entry, sample uploads ...).
/// </summary>
public static class GraderTaskCodes
{
    public const string Attendance = "Attendance";
    public const string AssignmentMarks = "AssignmentMarks";
    public const string QuizMarks = "QuizMarks";
    public const string ExamMarks = "ExamMarks";
    public const string ComponentMarks = "ComponentMarks";
    public const string Assignment = "Assignment";
    public const string Quiz = "Quiz";
    public const string ExamSamples = "ExamSamples";

    public static readonly string[] All =
    [
        Attendance,
        AssignmentMarks,
        QuizMarks,
        ExamMarks,
        ComponentMarks,
        Assignment,
        Quiz,
        ExamSamples
    ];

    /// <summary>Readable label for a task code (e.g. "QuizMarks" -> "Quiz marks").</summary>
    public static string Label(string? taskCode) => taskCode switch
    {
        Attendance => "Attendance",
        AssignmentMarks => "Assignment marks",
        QuizMarks => "Quiz marks",
        ExamMarks => "Exam marks",
        ComponentMarks => "Component marks",
        Assignment => "Assignment samples",
        Quiz => "Quiz samples",
        ExamSamples => "Exam samples",
        _ => taskCode ?? string.Empty
    };

    /// <summary>True when the code is one of the built-in task codes.</summary>
    public static bool IsValid(string? taskCode) =>
        All.Contains(taskCode, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the standard spelling of a built-in task code, or the trimmed text for custom tasks.
    /// </summary>
    public static string Normalize(string? taskCode)
    {
        if (string.IsNullOrWhiteSpace(taskCode))
        {
            return string.Empty;
        }

        return All.FirstOrDefault(x => x.Equals(taskCode.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? taskCode.Trim();
    }
}
