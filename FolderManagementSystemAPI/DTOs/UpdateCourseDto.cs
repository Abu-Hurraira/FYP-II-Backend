namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: edit a course's title, code or credit hours.</summary>
    public class UpdateCourseDto
    {
        public string CourseTitle { get; set; } = null!;

        public string CourseCode { get; set; } = null!;

        public int? ClassCreditHours { get; set; }

        public int? LabCreditHours { get; set; }
    }
}