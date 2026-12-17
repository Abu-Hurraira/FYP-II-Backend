// Data shapes for the PEO-PLO mapping matrix (yes/no ticks).
namespace FolderManagementSystemAPI.DTOs;

/// <summary>A PLO column of the PEO-PLO matrix.</summary>
public class PeoPloMatrixColumnDto
{
    public int PloId { get; set; }
    public string PloCode { get; set; } = string.Empty;
    public string ColumnLabel { get; set; } = string.Empty;
    public string PloDescription { get; set; } = string.Empty;
}

/// <summary>One PEO x PLO cell (ticked or not).</summary>
public class PeoPloMatrixCellDto
{
    public int PloId { get; set; }
    public int? MappingId { get; set; }
    public bool IsMapped { get; set; }
}

/// <summary>One PEO row of the PEO-PLO matrix.</summary>
public class PeoPloMatrixRowDto
{
    public int PeoId { get; set; }
    public string PeoCode { get; set; } = string.Empty;
    public string RowLabel { get; set; } = string.Empty;
    public string PeoDescription { get; set; } = string.Empty;
    public List<PeoPloMatrixCellDto> Cells { get; set; } = new();
}

/// <summary>The whole PEO-PLO matrix of a program.</summary>
public class PeoPloMatrixDto
{
    public int ProgramId { get; set; }
    public string ProgramName { get; set; } = string.Empty;
    public List<PeoPloMatrixColumnDto> Plos { get; set; } = new();
    public List<PeoPloMatrixRowDto> Peos { get; set; } = new();
}

/// <summary>Input: one PEO x PLO tick.</summary>
public class SavePeoPloMatrixCellDto
{
    public int PeoId { get; set; }
    public int PloId { get; set; }
    public bool IsMapped { get; set; }
}

/// <summary>Input: save many PEO-PLO ticks.</summary>
public class SavePeoPloMatrixDto
{
    public int MappedByUserId { get; set; }
    public List<SavePeoPloMatrixCellDto> Cells { get; set; } = new();
}

/// <summary>Input: save one PEO-PLO tick.</summary>
public class SavePeoPloSingleCellDto
{
    public int MappedByUserId { get; set; }
    public int PeoId { get; set; }
    public int PloId { get; set; }
    public bool IsMapped { get; set; }
}
