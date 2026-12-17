// Data shapes for HOD upload allocations: which uploads each section's teacher may do.
namespace FolderManagementSystemAPI.DTOs;

/// <summary>
/// Upload permissions of one offered course (CLOs, mappings, mid, final, folder template).
/// </summary>
public class HodUploadAllocationFlagsDto
{
    public bool Clos { get; set; }
    public bool CloPloMapping { get; set; }
    public bool CloTaskMapping { get; set; }
    public bool Mid { get; set; }
    public bool Final { get; set; }
    public bool FolderTemplate { get; set; }
}

/// <summary>Upload permissions with the offered course they belong to.</summary>
public class HodUploadAllocationItemDto : HodUploadAllocationFlagsDto
{
    public int OfferedCourseId { get; set; }
}

/// <summary>Input: save upload allocations for many offered courses.</summary>
public class SaveHodUploadAllocationDto
{
    public int HodUserId { get; set; }
    public bool Configured { get; set; }
    public List<HodUploadAllocationItemDto>? Items { get; set; }
    public Dictionary<string, HodUploadAllocationFlagsDto>? Allocations { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
