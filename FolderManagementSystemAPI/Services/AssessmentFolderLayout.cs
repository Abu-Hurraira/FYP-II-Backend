namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Nested layout under submitted-folder templates g / h / i:
/// Exams, Projects &amp;Assignment, Quizes.
/// </summary>
public static class AssessmentFolderLayout
{
    public const string Exams = "Exams";
    public const string ProjectsAndAssignment = "Projects &Assignment";
    public const string Quizes = "Quizes";

    public static readonly string[] BucketNames =
    [
        Exams,
        ProjectsAndAssignment,
        Quizes
    ];

    /// <summary>
    /// True for the course folder template sections that hold assessments (codes g, h, i).
    /// </summary>
    public static bool IsAssessmentTemplate(string? templateCode) =>
        string.Equals(templateCode, "g", StringComparison.OrdinalIgnoreCase)
        || string.Equals(templateCode, "h", StringComparison.OrdinalIgnoreCase)
        || string.Equals(templateCode, "i", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Maps an assessment type or file category to its folder bucket name (e.g. Quiz, Assignment, Mid,
    /// Final).
    /// </summary>
    public static string ResolveBucket(string? assessmentTypeOrCategory)
    {
        var value = (assessmentTypeOrCategory ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return ProjectsAndAssignment;
        }

        if (value.Contains("Quiz", StringComparison.OrdinalIgnoreCase))
        {
            return Quizes;
        }

        if (value.Contains("Mid", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Final", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Exam", StringComparison.OrdinalIgnoreCase))
        {
            return Exams;
        }

        return ProjectsAndAssignment;
    }

    /// <summary>
    /// The file categories that belong to one bucket inside an assessment folder section.
    /// </summary>
    public static IReadOnlyList<string> CategoriesForBucket(
        string templateCode,
        string bucketName,
        IEnumerable<string> allCategories)
    {
        var bucket = (bucketName ?? string.Empty).Trim();
        return allCategories
            .Where(category => string.Equals(ResolveBucket(category), bucket, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// Individual Best/Average/Worst uploads are staged privately and must not show
    /// in the submitted Samples folder — only the merged Samples Pack does.
    /// </summary>
    public static bool IsIndividualSampleCategory(string? fileCategory)
    {
        var value = (fileCategory ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return false;
        }

        return value.EndsWith(" Best Sample", StringComparison.OrdinalIgnoreCase)
            || value.EndsWith(" Average Sample", StringComparison.OrdinalIgnoreCase)
            || value.EndsWith(" Worst Sample", StringComparison.OrdinalIgnoreCase);
    }

    public const string SampleStagingFolderName = "_SampleStaging";
}
