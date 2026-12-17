// Login API: checks email/ARID + password and returns a JWT token, and lets a person switch between their
// student and grader accounts.
using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Models;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Controllers
{
    /// <summary>Endpoints api/Auth/login and api/Auth/switch-role.</summary>
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly FolderManagementDbContext _context;
        private readonly PasswordHasher<User> _passwordHasher;
        private readonly JwtTokenService _jwtTokenService;
        private readonly StudentAccountService _studentAccounts;

        /// <summary>Receives the database context, token service and other services it needs.</summary>
        public AuthController(
            FolderManagementDbContext context,
            JwtTokenService jwtTokenService,
            StudentAccountService studentAccounts)
        {
            _context = context;
            _passwordHasher = new PasswordHasher<User>();
            _jwtTokenService = jwtTokenService;
            _studentAccounts = studentAccounts;
        }

        /// <summary>Authenticates credentials and returns a JWT plus user profile.</summary>
        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Email))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Email or ARID number is required."
                });
            }

            if (string.IsNullOrWhiteSpace(dto.Password))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Password is required."
                });
            }

            var email = dto.Email.Trim().ToLower();

            // Faculty/admin sign in with email; students sign in with their ARID number (no "@").
            var isAridLogin = !email.Contains('@');
            User? user;
            if (isAridLogin)
            {
                user = await _studentAccounts.FindLoginByAridAsync(email);
                if (user == null && await _context.Students.AnyAsync(s => s.AridNo.ToLower() == email))
                {
                    // Student added after startup: create the missing login(s), then retry.
                    await _studentAccounts.EnsureAccountsAsync();
                    user = await _studentAccounts.FindLoginByAridAsync(email);
                }
            }
            else
            {
                user = await _context.Users
                    .Include(u => u.Role)
                    .FirstOrDefaultAsync(u => u.Email.ToLower() == email);
            }

            var invalidMessage = isAridLogin ? "Invalid ARID number or password." : "Invalid email or password.";
            if (user == null || string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                return Unauthorized(new
                {
                    success = false,
                    message = invalidMessage
                });
            }

            var passwordResult = _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                dto.Password
            );

            if (passwordResult == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = invalidMessage
                });
            }

            // A grader is also a student: sign in to the student portal first; the Grader workspace is one tab away.
            if (string.Equals(user.Role?.RoleName, StudentAccountService.GraderRoleName, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(user.AridNo))
            {
                var studentLogin = await _studentAccounts.FindLoginByAridAsync(user.AridNo);
                if (studentLogin == null && await _context.Students.AnyAsync(s => s.AridNo.ToLower() == user.AridNo.ToLower()))
                {
                    await _studentAccounts.EnsureAccountsAsync();
                    studentLogin = await _studentAccounts.FindLoginByAridAsync(user.AridNo);
                }

                if (studentLogin != null)
                {
                    user = studentLogin;
                }
            }

            return Ok(await BuildSessionAsync(user, "Login successful."));
        }

        /// <summary>Request body for switch-role: the role to switch to ("Student" or "Grader").</summary>
        public class SwitchRoleDto
        {
            public string Role { get; set; } = string.Empty;
        }

        /// <summary>
        /// Switch between the student portal and the grader workspace of the same person (linked by ARID number).
        /// Needs the current session only — no second password.
        /// </summary>
        [Authorize]
        [HttpPost("switch-role")]
        public async Task<IActionResult> SwitchRole(SwitchRoleDto dto)
        {
            if (!int.TryParse(User.FindFirst(JwtTokenService.UserIdClaim)?.Value, out var currentUserId))
            {
                return Unauthorized(new { success = false, message = "Session expired. Please sign in again." });
            }

            var current = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == currentUserId);
            if (current == null || string.IsNullOrWhiteSpace(current.AridNo))
            {
                return BadRequest(new { success = false, message = "This account has no linked student/grader account." });
            }

            var target = (dto.Role ?? string.Empty).Trim();
            User? other = null;
            if (target.Equals(StudentAccountService.GraderRoleName, StringComparison.OrdinalIgnoreCase))
            {
                other = await _studentAccounts.FindGraderByAridAsync(current.AridNo);
            }
            else if (target.Equals(StudentAccountService.RoleName, StringComparison.OrdinalIgnoreCase))
            {
                other = await _studentAccounts.FindLoginByAridAsync(current.AridNo);
            }

            if (other == null)
            {
                return BadRequest(new { success = false, message = $"You do not have a {target} account." });
            }

            return Ok(await BuildSessionAsync(other, $"Switched to {other.Role?.RoleName}."));
        }

        /// <summary>Token + profile; LinkedRoles lists the other role this person can switch to.</summary>
        private async Task<object> BuildSessionAsync(User user, string message)
        {
            var (token, expiresAtUtc) = _jwtTokenService.CreateToken(user);
            var linkedRoles = new List<string>();
            var roleName = user.Role?.RoleName;
            if (!string.IsNullOrWhiteSpace(user.AridNo))
            {
                if (string.Equals(roleName, StudentAccountService.RoleName, StringComparison.OrdinalIgnoreCase)
                    && await _studentAccounts.FindGraderByAridAsync(user.AridNo) != null)
                {
                    linkedRoles.Add(StudentAccountService.GraderRoleName);
                }
                else if (string.Equals(roleName, StudentAccountService.GraderRoleName, StringComparison.OrdinalIgnoreCase)
                         && await _studentAccounts.FindLoginByAridAsync(user.AridNo) != null)
                {
                    linkedRoles.Add(StudentAccountService.RoleName);
                }
            }

            return new
            {
                success = true,
                message,
                token,
                tokenType = "Bearer",
                expiresAtUtc,
                user = new
                {
                    user.UserId,
                    user.FullName,
                    user.Email,
                    user.RoleId,
                    RoleName = roleName,
                    user.Rank,
                    user.AridNo,
                    LinkedRoles = linkedRoles
                }
            };
        }
    }
}
