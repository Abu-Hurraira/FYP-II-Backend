// Data shapes for saved PLO/PEO list versions and copying them into a program.
namespace FolderManagementSystemAPI.DTOs;

/// <summary>The two outcome list types a version can hold: "PEO" or "PLO".</summary>
public static class OutcomeCatalogTypes
{
    public const string Peo = "PEO";
    public const string Plo = "PLO";

    /// <summary>True when the text is "PEO" or "PLO" (any letter case).</summary>
    public static bool IsValid(string? type) =>
        string.Equals(type, Peo, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(type, Plo, StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns the standard spelling "PLO" or "PEO" (anything not PLO becomes PEO).</summary>
    public static string Normalize(string type) =>
        string.Equals(type, Plo, StringComparison.OrdinalIgnoreCase) ? Plo : Peo;
}

/// <summary>One saved PLO/PEO list version in the list.</summary>
public class OutcomeCatalogVersionListItemDto
{
    public int OutcomeCatalogVersionId { get; set; }
    public string OutcomeType { get; set; } = string.Empty;
    public string VersionLabel { get; set; } = string.Empty;
    public string? SourceFileName { get; set; }
    public int ItemCount { get; set; }
    public int SourceProgramId { get; set; }
    public string SourceProgramName { get; set; } = string.Empty;
    public string? SourceProgramCode { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>One PLO/PEO inside a saved version, and whether the program already has it.</summary>
public class OutcomeCatalogVersionItemDto
{
    public int OutcomeCatalogVersionItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemDescription { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public bool AlreadyInProgram { get; set; }
}

/// <summary>A saved PLO/PEO version with all its items.</summary>
public class OutcomeCatalogVersionDetailDto
{
    public int OutcomeCatalogVersionId { get; set; }
    public string OutcomeType { get; set; } = string.Empty;
    public string VersionLabel { get; set; } = string.Empty;
    public string? SourceFileName { get; set; }
    public int ItemCount { get; set; }
    public int SourceProgramId { get; set; }
    public string SourceProgramName { get; set; } = string.Empty;
    public string? SourceProgramCode { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<OutcomeCatalogVersionItemDto> Items { get; set; } = new();
}

/// <summary>Input: copy chosen PLOs/PEOs from a version into a program.</summary>
public class ApplyOutcomeCatalogVersionDto
{
    public int TargetProgramId { get; set; }
    public List<int>? SelectedItemIds { get; set; }
}

/// <summary>Result of applying a PLO/PEO version.</summary>
public class ApplyOutcomeCatalogVersionResultDto
{
    public int AddedCount { get; set; }
    public int AlreadyLinkedCount { get; set; }
    public int SkippedCount { get; set; }
    public string Message { get; set; } = string.Empty;
}

/// <summary>One PLO/PEO row stored in a version snapshot.</summary>
public class OutcomeCatalogSnapshotItem
{
    public string ItemCode { get; set; } = string.Empty;
    public string ItemDescription { get; set; } = string.Empty;
}
