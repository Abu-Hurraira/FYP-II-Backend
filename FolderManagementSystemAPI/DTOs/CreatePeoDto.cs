namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: create a PEO for a program.</summary>
    public class CreatePeoDto
    {
        public int ProgramId { get; set; }

        public string PeoCode { get; set; } = null!;

        public string PeoDescription { get; set; } = null!;
    }
}