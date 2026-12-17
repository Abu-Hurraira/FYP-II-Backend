using FolderManagementSystemAPI.DTOs;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Works out how complete a course folder is: required vs uploaded files per sub-folder and the list of
/// missing items.
/// </summary>
public static class FolderProgressHelper
{
    /// <summary>
    /// Turns (template code, category, count) rows into a "code|category" -> file count lookup.
    /// </summary>
    public static Dictionary<string, int> BuildCategoryCountLookup(
        IEnumerable<(string TemplateCode, string Category, int Count)> rows)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Category))
            {
                continue;
            }

            counts[$"{row.TemplateCode}|{row.Category}"] = row.Count;
        }

        return counts;
    }

    /// <summary>Number of uploaded files for one sub-folder code and category (0 when none).</summary>
    public static int Count(Dictionary<string, int> counts, string code, string category)
    {
        return counts.TryGetValue($"{code}|{category}", out var value) ? value : 0;
    }

    /// <summary>
    /// Progress of one sub-folder: required and uploaded file counts, completeness and a short summary per
    /// category.
    /// </summary>
    public static FolderItemProgressResult BuildFolderProgress(
        string templateCode,
        Dictionary<string, int> counts)
    {
        var categories = new List<FolderCategoryProgressDto>();
        var required = 0;
        var uploaded = 0;
        var isComplete = true;

        void AddCategory(string category, int minimum)
        {
            var current = Count(counts, templateCode, category);
            categories.Add(new FolderCategoryProgressDto
            {
                Category = category,
                Required = minimum,
                Uploaded = current
            });
            required += minimum;
            uploaded += Math.Min(current, minimum);
            if (current < minimum)
            {
                isComplete = false;
            }
        }

        void AddSamplePack(string packCategory, string legacyBestCategory)
        {
            var current = Count(counts, templateCode, packCategory)
                + Count(counts, templateCode, legacyBestCategory);
            categories.Add(new FolderCategoryProgressDto
            {
                Category = packCategory,
                Required = 1,
                Uploaded = current
            });
            required += 1;
            uploaded += Math.Min(current, 1);
            if (current < 1)
            {
                isComplete = false;
            }
        }

        switch (templateCode.ToLowerInvariant())
        {
            case "g":
                AddCategory("Assignment Question", 4);
                AddCategory("Quiz Question", 8);
                AddCategory("Mid Exam Question", 1);
                AddCategory("Final Exam Question", 1);
                break;
            case "h":
                AddCategory("Assignment Solution", 4);
                AddCategory("Quiz Solution", 8);
                AddCategory("Mid Exam Solution", 1);
                AddCategory("Final Exam Solution", 1);
                break;
            case "i":
                // Merged pack (auto/manual) satisfies the type; legacy Best also counts.
                AddSamplePack("Assignment Samples Pack", "Assignment Best Sample");
                AddSamplePack("Quiz Samples Pack", "Quiz Best Sample");
                AddSamplePack("Mid Exam Samples Pack", "Mid Exam Best Sample");
                AddSamplePack("Final Exam Samples Pack", "Final Exam Best Sample");
                break;
            default:
                var defaultCategory = GetDefaultCategoryForTemplate(templateCode);
                if (!string.IsNullOrWhiteSpace(defaultCategory))
                {
                    AddCategory(defaultCategory, 1);
                }
                break;
        }

        var summary = templateCode.ToLowerInvariant() switch
        {
            "g" => BuildPairSummary(categories, "Assignment Question", "Quiz Question"),
            "h" => BuildPairSummary(categories, "Assignment Solution", "Quiz Solution"),
            "i" => $"{uploaded}/{required} samples",
            _ => $"{uploaded}/{Math.Max(required, 1)} files"
        };

        return new FolderItemProgressResult
        {
            RequiredFileCount = Math.Max(required, 1),
            UploadedFileCount = uploaded,
            IsComplete = isComplete,
            ProgressSummary = summary,
            CategoryProgress = categories
        };
    }

    /// <summary>Short list of required files that are still missing across the whole folder.</summary>
    public static List<string> BuildMissingPreview(Dictionary<string, int> counts)
    {
        var missing = new List<string>();

        void RequireAtLeastOne(string code, string folderName, string category)
        {
            if (Count(counts, code, category) < 1)
            {
                missing.Add($"{code}-{folderName}: missing {category}.");
            }
        }

        void RequireMinimum(string code, string folderName, string category, int minimum)
        {
            var current = Count(counts, code, category);
            if (current < minimum)
            {
                missing.Add($"{code}-{folderName}: {current}/{minimum} {category}.");
            }
        }

        RequireAtLeastOne("a", "Course Objectives", "Course Objective");
        RequireAtLeastOne("b", "CLO-GA-Mapping", "CLO-GA Mapping");
        RequireAtLeastOne("c", "Course Contents", "Course Content");
        RequireAtLeastOne("d", "Weekly Plan", "Weekly Plan");
        RequireAtLeastOne("e", "Attendance Record", "Attendance Record");
        RequireAtLeastOne("f", "Reference Material", "Reference Material");

        RequireMinimum("g", "Quiz-Assignments-Exams", "Assignment Question", 4);
        RequireMinimum("g", "Quiz-Assignments-Exams", "Quiz Question", 8);
        RequireMinimum("g", "Quiz-Assignments-Exams", "Mid Exam Question", 1);
        RequireMinimum("g", "Quiz-Assignments-Exams", "Final Exam Question", 1);

        RequireMinimum("h", "Solutions", "Assignment Solution", 4);
        RequireMinimum("h", "Solutions", "Quiz Solution", 8);
        RequireMinimum("h", "Solutions", "Mid Exam Solution", 1);
        RequireMinimum("h", "Solutions", "Final Exam Solution", 1);

        void RequireSamplePack(string packCategory, string legacyBestCategory)
        {
            if (Count(counts, "i", packCategory) + Count(counts, "i", legacyBestCategory) < 1)
            {
                missing.Add($"i-Samples: missing {packCategory}.");
            }
        }

        RequireSamplePack("Assignment Samples Pack", "Assignment Best Sample");
        RequireSamplePack("Quiz Samples Pack", "Quiz Best Sample");
        RequireSamplePack("Mid Exam Samples Pack", "Mid Exam Best Sample");
        RequireSamplePack("Final Exam Samples Pack", "Final Exam Best Sample");

        RequireAtLeastOne("j", "Marks Distribution and Grading", "Marks Distribution and Grading");
        RequireAtLeastOne("k", "Result", "Result");
        RequireAtLeastOne("l", "Outcomes Assessment", "Outcomes Assessment");
        RequireAtLeastOne("m", "Technology Involved", "Technology Involved");
        RequireAtLeastOne("n", "Design Techniques Practiced", "Design Techniques Practiced");
        RequireAtLeastOne("o", "FCAR Report", "Complete Analysis of Course");

        return missing;
    }

    /// <summary>Summary text for two paired categories, e.g. question paper and solution.</summary>
    private static string BuildPairSummary(
        List<FolderCategoryProgressDto> categories,
        string firstCategory,
        string secondCategory)
    {
        var first = categories.FirstOrDefault(c => c.Category == firstCategory);
        var second = categories.FirstOrDefault(c => c.Category == secondCategory);

        return $"Assign {first?.Uploaded ?? 0}/{first?.Required ?? 0} · Quiz {second?.Uploaded ?? 0}/{second?.Required ?? 0}";
    }

    /// <summary>
    /// Default file category of a template sub-folder (a = Course Objective, b = CLO-GA Mapping ...).
    /// </summary>
    private static string? GetDefaultCategoryForTemplate(string templateCode)
    {
        return templateCode.ToLowerInvariant() switch
        {
            "a" => "Course Objective",
            "b" => "CLO-GA Mapping",
            "c" => "Course Content",
            "d" => "Weekly Plan",
            "e" => "Attendance Record",
            "f" => "Reference Material",
            "j" => "Marks Distribution and Grading",
            "k" => "Result",
            "l" => "Outcomes Assessment",
            "m" => "Technology Involved",
            "n" => "Design Techniques Practiced",
            "o" => "Complete Analysis of Course", // stored category; folder displays as FCAR Report
            _ => null
        };
    }

    /// <summary>Result of a sub-folder progress check.</summary>
    public sealed class FolderItemProgressResult
    {
        public int RequiredFileCount { get; set; }
        public int UploadedFileCount { get; set; }
        public bool IsComplete { get; set; }
        public string ProgressSummary { get; set; } = string.Empty;
        public List<FolderCategoryProgressDto> CategoryProgress { get; set; } = new();
    }
}
