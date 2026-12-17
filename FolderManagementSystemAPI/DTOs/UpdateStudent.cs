namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: edit a student's details.</summary>
    public class UpdateStudentDto
    {
        public int SectionId { get; set; }

        public string FullName { get; set; } = null!;

        public string AridNo { get; set; } = null!;

        public string? Email { get; set; }
    }
}