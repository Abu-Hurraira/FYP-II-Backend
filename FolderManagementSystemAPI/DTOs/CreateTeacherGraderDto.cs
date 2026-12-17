namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>A teacher creates a grader account by hand; it is allocated to that teacher.</summary>
    public class CreateTeacherGraderDto
    {
        public int TeacherUserId { get; set; }

        public string FullName { get; set; } = null!;

        public string Email { get; set; } = null!;

        public string Password { get; set; } = null!;

        /// <summary>"Student" or "Junior Lecturer".</summary>
        public string GraderType { get; set; } = "Student";

        /// <summary>Required for a student grader; links the grader account to the student account.</summary>
        public string? AridNo { get; set; }
    }
}
