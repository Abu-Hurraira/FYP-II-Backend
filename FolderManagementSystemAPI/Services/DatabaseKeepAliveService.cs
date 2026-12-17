using FolderManagementSystemAPI.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Keeps the database warm. SQL Server LocalDB stops (and drops its cache) after a few idle
/// minutes, which made the next request — e.g. switching the Active Program — take 20–30 s.
/// A tiny query once a minute keeps one connection alive so pages stay fast.
/// </summary>
public sealed class DatabaseKeepAliveService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private readonly string? _connectionString;
    private readonly ILogger<DatabaseKeepAliveService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;

    /// <summary>
    /// Reads the connection string and keeps the logger and scope factory for the background loop.
    /// </summary>
    public DatabaseKeepAliveService(
        IConfiguration configuration,
        ILogger<DatabaseKeepAliveService> logger,
        IServiceScopeFactory scopeFactory)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection");
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    /// <summary>
    /// The first EF query after startup builds the data model (~5-10 s). Do it now so the
    /// first page a user opens is not the one that waits.
    /// </summary>
    private async Task WarmUpAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<FolderManagementDbContext>();
            await db.Assessments.AsNoTracking().Include(a => a.AssessmentType).Take(1).ToListAsync(stoppingToken);
            await db.OfferedCourses.AsNoTracking().Include(o => o.Course).Take(1).ToListAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogDebug(ex, "Database warm-up failed.");
        }
    }

    /// <summary>
    /// Background loop: after start-up warms the database, then pings it now and then so the first page load
    /// stays fast.
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(_connectionString)) return;

        // Let the web server start listening first, then warm up in the background.
        await Task.Yield();
        await WarmUpAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = new SqlConnection(_connectionString);
                await connection.OpenAsync(stoppingToken);
                await using var command = new SqlCommand("SELECT 1", connection);
                await command.ExecuteScalarAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Database keep-alive ping failed.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
