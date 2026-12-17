namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: edit a program's name or code.</summary>
    public class UpdateAcademicProgramDto
    {
        public string ProgramName { get; set; } = null!;

        public string? ProgramCode { get; set; }
    }
}