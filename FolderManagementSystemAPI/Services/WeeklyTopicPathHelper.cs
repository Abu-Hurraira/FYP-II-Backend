using System.Text.RegularExpressions;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Sanitizes and validates Excel TopicPath values (Parent &gt; Child).
/// </summary>
public static class WeeklyTopicPathHelper
{
    public const int MaxTopicTitleLength = 280;
    public const int MaxPathDepth = 4;

    /// <summary>
    /// Cleans a topic title: removes control characters, collapses spaces and cuts it to the maximum length.
    /// </summary>
    public static string SanitizeTopicTitle(string? title)
    {
        var text = (title ?? string.Empty).Trim();
        text = Regex.Replace(text, @"[\u0000-\u001F\u007F-\u009F]", " ");
        text = Regex.Replace(text, @"\s+", " ").Trim();
        if (text.Length > MaxTopicTitleLength)
        {
            text = text[..MaxTopicTitleLength].Trim();
        }

        return text;
    }

    /// <summary>True when a cleaned title is 2-280 characters long.</summary>
    public static bool IsValidTopicTitle(string? title)
    {
        var text = SanitizeTopicTitle(title);
        return text.Length is >= 2 and <= MaxTopicTitleLength;
    }

    /// <summary>
    /// True when a "Parent > Child" path has 1-4 levels and every level is a valid title.
    /// </summary>
    public static bool IsValidTopicPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var parts = path.Split('>', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length is > 0 and <= MaxPathDepth && parts.All(IsValidTopicTitle);
    }

    /// <summary>Rebuilds a topic path with clean titles joined by " > ".</summary>
    public static string NormalizeTopicPath(string topicPath)
    {
        return string.Join(
            " > ",
            topicPath
                .Split('>', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(SanitizeTopicTitle)
                .Where(IsValidTopicTitle));
    }
}
