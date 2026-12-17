namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: create a login account (name, email, password, role, rank, ARID number).</summary>
    public class CreateUserDto
    {
        public string FullName { get; set; } = null!;

        public string Email { get; set; } = null!;

        public string Password { get; set; } = null!;

        public int RoleId { get; set; }

        public string? Rank { get; set; }

        public string? AridNo { get; set; }
    }
}
