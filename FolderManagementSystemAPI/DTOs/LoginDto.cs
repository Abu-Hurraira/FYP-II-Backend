namespace FolderManagementSystemAPI.DTOs
{
    /// <summary>Input: login with email (or ARID number for students) and password.</summary>
    public class LoginDto
    {
        public string Email { get; set; } = null!;

        public string Password { get; set; } = null!;
    }
}