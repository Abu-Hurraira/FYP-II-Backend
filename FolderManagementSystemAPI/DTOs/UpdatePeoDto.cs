namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: edit a PEO.</summary>
    public class UpdatePeoDto
    {
        public int ProgramId { get; set; }

        public string PeoCode { get; set; } = null!;

        public string PeoDescription { get; set; } = null!;
    }
}