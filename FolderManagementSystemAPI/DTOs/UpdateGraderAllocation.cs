namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: change which teacher or grader an allocation links.</summary>
    public class UpdateGraderAllocationDto
    {
        public int TeacherUserId { get; set; }

        public int GraderUserId { get; set; }
    }
}