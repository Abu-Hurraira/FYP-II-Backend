namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: create a degree program (name and code, e.g. BSCS).</summary>
    public class CreateAcademicProgramDto
    {
        public string ProgramName { get; set; } = null!;

        public string? ProgramCode { get; set; }
    }
}