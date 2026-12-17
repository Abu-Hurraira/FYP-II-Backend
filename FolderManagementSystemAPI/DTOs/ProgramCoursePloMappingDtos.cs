// Data shapes for the Course-PLO mapping (which courses contribute how much to each PLO).
namespace FolderManagementSystemAPI.DTOs;

/// <summary>A course of the program with how many PLOs it maps to and its total %.</summary>
public class ProgramCourseMappingListItemDto
{
    public int ProgramCourseId { get; set; }
    public int ProgramId { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public int MappedPloCount { get; set; }
    public int TotalPloCount { get; set; }
    public decimal TotalPercentage { get; set; }
    public bool IsComplete { get; set; }
}

/// <summary>Input: add a course to the program.</summary>
public class AddProgramCourseDto
{
    public int CourseId { get; set; }
}

/// <summary>One PLO of a course with its mapping %.</summary>
public class ProgramCoursePloMappingItemDto
{
    public int? MappingId { get; set; }
    public int PloId { get; set; }
    public string PloCode { get; set; } = string.Empty;
    public string PloDescription { get; set; } = string.Empty;
    public decimal? Percentage { get; set; }
    public bool IsMapped { get; set; }
}

/// <summary>All PLO mappings of one course.</summary>
public class ProgramCoursePloMappingGridDto
{
    public int ProgramCourseId { get; set; }
    public int ProgramId { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string ProgramName { get; set; } = string.Empty;
    public int TotalPloCount { get; set; }
    public decimal TotalPercentage { get; set; }
    public List<ProgramCoursePloMappingItemDto> Plos { get; set; } = new();
}

/// <summary>Input: one PLO % for a course.</summary>
public class SaveProgramCoursePloMappingItemDto
{
    public int PloId { get; set; }
    public decimal? Percentage { get; set; }
}

/// <summary>Input: save all PLO % of a course.</summary>
public class SaveProgramCoursePloMappingsDto
{
    public int MappedByUserId { get; set; }
    public List<SaveProgramCoursePloMappingItemDto> Mappings { get; set; } = new();
}

/// <summary>A PLO column of the program Course-PLO matrix.</summary>
public class ProgramPloMatrixColumnDto
{
    public int PloId { get; set; }
    public string PloCode { get; set; } = string.Empty;
    public string ColumnLabel { get; set; } = string.Empty;
    public string PloDescription { get; set; } = string.Empty;
}

/// <summary>One course x PLO cell and its %.</summary>
public class ProgramPloMatrixCellDto
{
    public int PloId { get; set; }
    public int? MappingId { get; set; }
    public decimal? Percentage { get; set; }
}

/// <summary>One course row of the program Course-PLO matrix.</summary>
public class ProgramPloMatrixRowDto
{
    public int ProgramCourseId { get; set; }
    public int CourseId { get; set; }
    public string ShortLabel { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public int? ClassCreditHours { get; set; }
    public int? LabCreditHours { get; set; }
    public List<ProgramPloMatrixCellDto> Cells { get; set; } = new();
}

/// <summary>The whole Course-PLO matrix of a program with PLO column capacities.</summary>
public class ProgramPloMatrixDto
{
    public int ProgramId { get; set; }
    public string ProgramName { get; set; } = string.Empty;
    public List<ProgramPloMatrixColumnDto> Plos { get; set; } = new();
    public List<ProgramPloMatrixRowDto> Courses { get; set; } = new();
    public List<PloColumnCapacityDto> PloColumnCapacities { get; set; } = new();
}

/// <summary>Input: one course x PLO cell.</summary>
public class SaveProgramPloMatrixCellDto
{
    public int ProgramCourseId { get; set; }
    public int PloId { get; set; }
    public decimal? Percentage { get; set; }
}

/// <summary>Input: save many Course-PLO cells.</summary>
public class SaveProgramPloMatrixDto
{
    public int MappedByUserId { get; set; }
    public List<SaveProgramPloMatrixCellDto> Cells { get; set; } = new();
}

/// <summary>How much of a PLO is used across courses and how much is left (max 100%).</summary>
public class PloColumnCapacityDto
{
    public int PloId { get; set; }
    public decimal UsedPercentage { get; set; }
    public decimal RemainingPercentage { get; set; }
}

/// <summary>Input: save one Course-PLO cell.</summary>
public class SaveProgramPloSingleCellDto
{
    public int MappedByUserId { get; set; }
    public int ProgramCourseId { get; set; }
    public int PloId { get; set; }
    public decimal? Percentage { get; set; }
}
