namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: create a catalog course (title, code, class and lab credit hours).</summary>
    public class CreateCourseDto
    {
        public string CourseTitle { get; set; } = null!;

        public string CourseCode { get; set; } = null!;

        public int? ClassCreditHours { get; set; }

        public int? LabCreditHours { get; set; }
    }
}