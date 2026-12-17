using System;
using System.Collections.Generic;

namespace WebApplication1.Models.TeacherScaffold;

/// <summary>
/// Database table TeacherPermissionTypes: the list of teacher permissions (Manage CLOs, upload weekly
/// content, mappings ...).
/// </summary>
public partial class TeacherPermissionType
{
    public int PermissionTypeId { get; set; }

    public string PermissionType { get; set; } = null!;

    public virtual ICollection<TeacherPermission> TeacherPermissions { get; set; } = new List<TeacherPermission>();
}
