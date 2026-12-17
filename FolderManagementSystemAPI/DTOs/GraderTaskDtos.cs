// Data shapes for grader tasks: what a teacher allows a grader to do on each course.
namespace FolderManagementSystemAPI.DTOs;

/// <summary>One task type a grader can be given (e.g. Quiz marks).</summary>
public class GraderTaskCatalogItemDto
{
    public string TaskCode { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
}

/// <summary>Whether a task is assigned to the grader on a course, and its progress.</summary>
public class GraderTaskProgressDto
{
    public string TaskCode { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public bool Assigned { get; set; }
    public string ProgressText { get; set; } = string.Empty;
    public int Done { get; set; }
    public int Total { get; set; }
}

/// <summary>A course where a grader has tasks, with the teacher and task list.</summary>
public class GraderAssignedCourseDto
{
    public int GraderAllocationId { get; set; }
    public int OfferedCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public int TeacherUserId { get; set; }
    public string TeacherName { get; set; } = string.Empty;
    public string TeacherEmail { get; set; } = string.Empty;
    public List<GraderTaskProgressDto> Tasks { get; set; } = new();
}

/// <summary>One grader of a teacher with all the teacher's courses and tasks.</summary>
public class TeacherGraderWorkspaceDto
{
    public int GraderAllocationId { get; set; }
    public int GraderUserId { get; set; }
    public string GraderName { get; set; } = string.Empty;
    public string GraderEmail { get; set; } = string.Empty;
    public List<GraderAssignedCourseDto> Courses { get; set; } = new();
}

/// <summary>The teacher's "My Graders" page: task catalog and graders.</summary>
public class TeacherGraderTasksPageDto
{
    public List<GraderTaskCatalogItemDto> Catalog { get; set; } = new();
    public List<TeacherGraderWorkspaceDto> Graders { get; set; } = new();
}

/// <summary>Input: one task to assign (built-in code or custom title).</summary>
public class SaveGraderTaskItemDto
{
    public string TaskCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
}

/// <summary>Input: save the task list of one grader on one course.</summary>
public class SaveGraderTasksDto
{
    public int TeacherUserId { get; set; }
    public int GraderAllocationId { get; set; }
    public int OfferedCourseId { get; set; }
    /// <summary>Optional: selected program, so the returned page stays scoped to it.</summary>
    public int? ProgramId { get; set; }
    public List<string> TaskCodes { get; set; } = new();
    public List<SaveGraderTaskItemDto> Tasks { get; set; } = new();
}
