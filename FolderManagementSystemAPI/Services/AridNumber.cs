using System.Text.RegularExpressions;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// ARID number format: YYYY-Arid-NNNN (e.g. 2023-Arid-0184).
/// Input is accepted in any letter case and stored in the standard casing.
/// </summary>
public static partial class AridNumber
{
    public const string FormatHint = "ARID number must be in the format YYYY-Arid-NNNN, e.g. 2023-Arid-0184.";

    [GeneratedRegex(@"^\s*(\d{4})-arid-(\d{4})\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();

    /// <summary>Returns the standard form (2023-Arid-0184), or null when the input is not a valid ARID number.</summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var match = Pattern().Match(input);
        return match.Success ? $"{match.Groups[1].Value}-Arid-{match.Groups[2].Value}" : null;
    }
}
