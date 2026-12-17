namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: allocate a grader account to a teacher (Admin).</summary>
    public class CreateGraderAllocationDto
    {
        public int TeacherUserId { get; set; }

        public int GraderUserId { get; set; }
    }
}