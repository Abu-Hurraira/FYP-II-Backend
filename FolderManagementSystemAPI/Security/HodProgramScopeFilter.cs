using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FolderManagementSystemAPI.Security;

/// <summary>
/// Every program has its own HOD. For an HOD login, this filter looks at the IDs in the request
/// (programId, sessionId, offeredCourseId, submissionId ...), finds which program they belong to,
/// and answers 403 when that program is not theirs. Changing an ID in the URL therefore does not help.
///
/// HOD pages: only programs the user heads.
/// Teaching pages: also courses the user teaches, because an HOD can teach in another HOD's program.
/// Other roles are not affected.
/// </summary>
public sealed class HodProgramScopeFilter : IAsyncActionFilter
{
    private readonly HodProgramService _hodPrograms;

    /// <summary>Receives the service that knows HODs and their programs.</summary>
    public HodProgramScopeFilter(HodProgramService hodPrograms)
    {
        _hodPrograms = hodPrograms;
    }

    /// <summary>Controllers used only for HOD/program management: teaching there is not enough.</summary>
    private static readonly HashSet<string> HodOnlyControllers = new(StringComparer.OrdinalIgnoreCase)
    {
        "AcademicPrograms", "AcademicSessions", "Sections", "OfferedCourses", "Students", "Courses",
        "Peos", "PLOs", "PEOPLEMappings", "ProgramCoursePLOMappings",
        "CourseCatalogVersions", "OutcomeCatalogVersions",
        "HodDashboard", "HodFolder", "HodContentReview", "HodCloReview", "TeacherPermissions"
    };

    /// <summary>What a plain "id" in the URL means for each controller.</summary>
    private static readonly Dictionary<string, string> IdMeaning = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AcademicPrograms"] = "programId",
        ["AcademicSessions"] = "sessionId",
        ["Sections"] = "sectionId",
        ["OfferedCourses"] = "offeredCourseId",
        ["Students"] = "studentId",
        ["Peos"] = "peoId",
        ["PLOs"] = "ploId"
    };

    /// <summary>ID names that tell which program a request is about.</summary>
    private static readonly HashSet<string> ProgramIdNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "programId", "targetProgramId", "sessionId", "sectionId", "studentId", "peoId", "ploId",
        "offeredCourseId", "currentOfferedCourseId", "programCourseId", "submissionId", "cloId",
        "mappingId", "assessmentId", "directoryId", "fileId"
    };

    /// <summary>Runs before every API action and blocks an HOD from another HOD's program.</summary>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var hodUserId = HodProgramService.GetHodCallerId(context.HttpContext.User);
        if (hodUserId == null)
        {
            await next();
            return;
        }

        var controller = (context.ActionDescriptor as ControllerActionDescriptor)?.ControllerName ?? string.Empty;
        var hodOnly = HodOnlyControllers.Contains(controller);
        // Catalog pages may copy FROM any program, so there only the target program is checked.
        var isCatalog = controller.EndsWith("CatalogVersions", StringComparison.OrdinalIgnoreCase);

        foreach (var (name, id) in ReadIds(context, controller))
        {
            if (isCatalog && !name.Equals("targetProgramId", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var scope = await _hodPrograms.ResolveAsync(name, id);
            if (scope == null || await _hodPrograms.IsHodOfProgramAsync(hodUserId.Value, scope.ProgramId))
            {
                continue;
            }

            // A student's results across a whole program belong to that program's HOD, not to one teacher.
            var programWideResults = controller.Equals("CloAttainment", StringComparison.OrdinalIgnoreCase)
                && name.Equals("programId", StringComparison.OrdinalIgnoreCase);

            if (!hodOnly && !programWideResults && await _hodPrograms.TeachesInAsync(hodUserId.Value, scope))
            {
                continue;
            }

            context.Result = new ObjectResult(new { message = "You are not the HOD of this program." })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        await next();
    }

    /// <summary>Collects the program-related IDs from the URL, query, form and request body.</summary>
    private static List<(string Name, int Id)> ReadIds(ActionExecutingContext context, string controller)
    {
        var ids = new List<(string Name, int Id)>();

        void Add(string name, object? value)
        {
            if (value is int id && id > 0 && ProgramIdNames.Contains(name))
            {
                ids.Add((name, id));
            }
        }

        foreach (var (argumentName, value) in context.ActionArguments)
        {
            if (value == null)
            {
                continue;
            }

            if (value is int)
            {
                var name = argumentName.Equals("id", StringComparison.OrdinalIgnoreCase)
                           && IdMeaning.TryGetValue(controller, out var meaning)
                    ? meaning
                    : argumentName;
                Add(name, value);
                continue;
            }

            // Request body (DTO): check its ID properties too, so a record cannot be moved to another program.
            var type = value.GetType();
            if (type.Namespace?.StartsWith("FolderManagementSystemAPI", StringComparison.Ordinal) == true)
            {
                foreach (var property in type.GetProperties())
                {
                    if (property.GetIndexParameters().Length == 0 && ProgramIdNames.Contains(property.Name))
                    {
                        Add(property.Name, property.GetValue(value));
                    }
                }
            }
        }

        return ids;
    }
}
