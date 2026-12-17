namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: edit a session's title or academic year.</summary>
    public class UpdateAcademicSessionDto
    {
        public int ProgramId { get; set; }

        public string SessionTitle { get; set; } = null!;

        public string? AcademicYear { get; set; }
    }
}