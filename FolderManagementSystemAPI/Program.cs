// App startup: reads JWT settings, registers controllers (login required on every endpoint + caller-ID and
// student-scope filters), Swagger, the SQL Server database, JWT authentication, all services and CORS, then
// starts the web API.
using System.Text;
using FolderManagementSystemAPI.Models;
using FolderManagementSystemAPI.Options;
using FolderManagementSystemAPI.Security;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? new JwtOptions();

if (string.IsNullOrWhiteSpace(jwtOptions.Key) || jwtOptions.Key.Length < 32)
{
    throw new InvalidOperationException(
        "Configure Jwt:Key in appsettings (at least 32 characters) before starting the API.");
}

builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<EnforceCallerUserIdFilter>();
builder.Services.AddScoped<HodProgramScopeFilter>();

builder.Services.AddControllers(options =>
{
    var policy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
    options.Filters.Add(new AuthorizeFilter(policy));
    options.Filters.Add<EnforceCallerUserIdFilter>();
    options.Filters.Add<StudentScopeFilter>();
    // An HOD may only work in programs they head (or courses they teach).
    options.Filters.Add<HodProgramScopeFilter>();
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Split queries: Include chains load as several small queries instead of one wide join.
// The single join asked SQL Server for a large sort-memory grant; when LocalDB is short on
// memory it queued ~25 s (RESOURCE_SEMAPHORE) and pages timed out.
builder.Services.AddDbContext<FolderManagementDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
builder.Services.AddHostedService<DatabaseKeepAliveService>();
builder.Services.AddScoped<StudentAccountService>();
builder.Services.AddHostedService<StudentAccountStartupService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Keep claim type URIs as written in the token (user id / role).
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ClockSkew = TimeSpan.FromMinutes(2),
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
            NameClaimType = System.Security.Claims.ClaimTypes.NameIdentifier
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddScoped<GraderAccessService>();
builder.Services.AddScoped<HodProgramService>();
builder.Services.AddScoped<TeacherPermissionService>();
builder.Services.AddScoped<HodCoursesDashboardService>();
builder.Services.AddScoped<SessionScopeService>();
builder.Services.AddScoped<ContentSubmissionService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<CloAttainmentService>();
builder.Services.AddScoped<FolderDraftStorageService>();
builder.Services.AddScoped<FolderAutoContentService>();
builder.Services.AddScoped<CourseFolderProvisioningService>();
builder.Services.AddScoped<AssessmentCourseFolderLinkService>();
builder.Services.AddScoped<AssessmentFolderSyncService>();
builder.Services.AddScoped<AssessmentSamplePackService>();
builder.Services.AddScoped<CourseResultService>();
builder.Services.AddScoped<FcarReportService>();
builder.Services.AddScoped<CourseCatalogVersionService>();
builder.Services.AddScoped<OutcomeCatalogVersionService>();
// QUESTION-POOL (switched off). TO SWITCH ON: remove the // from the next line.
// builder.Services.AddScoped<QuestionPoolService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactNative", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
                  .AllowAnyMethod()
                  .WithExposedHeaders("Content-Disposition");
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

//app.UseHttpsRedirection();

app.UseCors("AllowReactNative");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
