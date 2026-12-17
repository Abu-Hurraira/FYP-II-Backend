using FolderManagementSystemAPI.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Student portal accounts. Students sign in with their ARID number + password.
/// One login (Users row, role "Student") exists per ARID number; it is linked to every
/// Students row with that ARID (a student can appear in more than one program/section).
/// Users.Email must be unique and some students already have grader logins with their real
/// email, so student logins use an internal address ({arid}@students.fms); the real email
/// stays on the Students record.
/// </summary>
public sealed class StudentAccountService
{
    public const string RoleName = "Student";
    public const string LoginEmailDomain = "students.fms";

    private readonly FolderManagementDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly ILogger<StudentAccountService> _logger;
    private readonly PasswordHasher<User> _passwordHasher = new();

    /// <summary>
    /// Keeps the database context, configuration (default student password) and logger.
    /// </summary>
    public StudentAccountService(
        FolderManagementDbContext context,
        IConfiguration configuration,
        ILogger<StudentAccountService> logger)
    {
        _context = context;
        _configuration = configuration;
        _logger = logger;
    }

    public static string NormalizeArid(string? aridNo) => (aridNo ?? string.Empty).Trim().ToLowerInvariant();

    public static string LoginEmailFor(string aridNo) => $"{NormalizeArid(aridNo)}@{LoginEmailDomain}";

    /// <summary>Makes sure the "Student" role exists and returns its id.</summary>
    public async Task<int> EnsureRoleAsync()
    {
        var role = await _context.Roles.FirstOrDefaultAsync(r => r.RoleName == RoleName);
        if (role != null)
        {
            return role.RoleId;
        }

        role = new Role { RoleName = RoleName };
        _context.Roles.Add(role);
        await _context.SaveChangesAsync();
        return role.RoleId;
    }

    // Startup and an ARID login can both create accounts; never let them run at the same time.
    private static readonly SemaphoreSlim EnsureLock = new(1, 1);

    /// <summary>Creates missing student logins with the configured default password. Returns how many were created.</summary>
    public async Task<int> EnsureAccountsAsync()
    {
        await EnsureLock.WaitAsync();
        try
        {
            return await EnsureAccountsCoreAsync();
        }
        finally
        {
            EnsureLock.Release();
        }
    }

    /// <summary>
    /// Creates a login account for every student that does not have one yet, using the default password from
    /// settings.
    /// </summary>
    private async Task<int> EnsureAccountsCoreAsync()
    {
        var defaultPassword = _configuration["StudentPortal:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(defaultPassword))
        {
            _logger.LogWarning("StudentPortal:DefaultPassword is not configured; student logins were not created.");
            return 0;
        }

        var roleId = await EnsureRoleAsync();

        var students = await _context.Students.AsNoTracking()
            .Where(s => s.AridNo != null && s.AridNo != "")
            .OrderBy(s => s.StudentId)
            .Select(s => new { s.AridNo, s.FullName })
            .ToListAsync();

        var existingArids = (await _context.Users.AsNoTracking()
                .Where(u => u.RoleId == roleId && u.AridNo != null)
                .Select(u => u.AridNo!)
                .ToListAsync())
            .Select(NormalizeArid)
            .ToHashSet();
        var existingEmails = (await _context.Users.AsNoTracking().Select(u => u.Email).ToListAsync())
            .Select(e => e.ToLowerInvariant())
            .ToHashSet();

        var created = 0;
        foreach (var student in students.GroupBy(s => NormalizeArid(s.AridNo)).Select(g => g.First()))
        {
            var key = NormalizeArid(student.AridNo);
            if (existingArids.Contains(key))
            {
                continue;
            }

            var email = LoginEmailFor(student.AridNo);
            if (existingEmails.Contains(email))
            {
                continue;
            }

            var user = new User
            {
                FullName = student.FullName,
                Email = email,
                RoleId = roleId,
                AridNo = student.AridNo.Trim()
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, defaultPassword);
            _context.Users.Add(user);
            existingArids.Add(key);
            existingEmails.Add(email);
            created++;
        }

        if (created > 0)
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("Created {Count} student portal login(s).", created);
        }

        return created;
    }

    /// <summary>The student login for an ARID number, or null.</summary>
    public async Task<User?> FindLoginByAridAsync(string aridNo)
    {
        var key = NormalizeArid(aridNo);
        if (key.Length == 0)
        {
            return null;
        }

        return await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Role.RoleName == RoleName && u.AridNo != null && u.AridNo.ToLower() == key);
    }

    public const string GraderRoleName = "Grader";

    /// <summary>The grader account of the student with this ARID number (a grader is also a student), or null.</summary>
    public async Task<User?> FindGraderByAridAsync(string? aridNo)
    {
        var key = NormalizeArid(aridNo ?? string.Empty);
        if (key.Length == 0)
        {
            return null;
        }

        return await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Role.RoleName == GraderRoleName && u.AridNo != null && u.AridNo.ToLower() == key);
    }
}

/// <summary>Creates missing student logins once when the API starts.</summary>
public sealed class StudentAccountStartupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<StudentAccountStartupService> _logger;

    /// <summary>
    /// Background service that creates missing student logins after the web server starts.
    /// </summary>
    public StudentAccountStartupService(IServiceScopeFactory scopeFactory, ILogger<StudentAccountStartupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <summary>
    /// Runs once at start-up without blocking the server: creates missing student accounts and logs the
    /// result.
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Never hold up the web server: start listening first, then create logins in the background.
        await Task.Yield();
        try
        {
            using var scope = _scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<StudentAccountService>().EnsureAccountsAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not create student portal logins at startup.");
        }
    }
}
