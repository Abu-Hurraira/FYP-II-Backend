namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: change an offered course's section, course or teacher.</summary>
    public class UpdateOfferedCourseDto
    {
        public int SectionId { get; set; }

        public int CourseId { get; set; }

        public int TeacherUserId { get; set; }
    }
}