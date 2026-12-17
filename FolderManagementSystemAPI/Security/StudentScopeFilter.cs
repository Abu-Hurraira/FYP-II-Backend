using System.Security.Claims;
using FolderManagementSystemAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FolderManagementSystemAPI.Security;

/// <summary>
/// Student logins may only use the student portal API (and login). Every other endpoint —
/// teacher, HOD, admin, marks entry, other students' data — is refused for a Student token.
/// </summary>
public sealed class StudentScopeFilter : IAsyncActionFilter
{
    private static readonly HashSet<string> AllowedControllers = new(StringComparer.OrdinalIgnoreCase)
    {
        "StudentPortal",
        "Auth"
    };

    /// <summary>
    /// Runs before every API action: a Student token may only call the allowed student-portal controllers;
    /// everything else gets 403.
    /// </summary>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        var role = user?.FindFirstValue(JwtTokenService.RoleClaim) ?? user?.FindFirstValue(ClaimTypes.Role);
        if (user?.Identity?.IsAuthenticated == true
            && string.Equals(role, StudentAccountService.RoleName, StringComparison.OrdinalIgnoreCase))
        {
            var controller = (context.ActionDescriptor as ControllerActionDescriptor)?.ControllerName;
            if (controller == null || !AllowedControllers.Contains(controller))
            {
                context.Result = new ObjectResult(new { message = "Students can only use the student portal." })
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
                return;
            }
        }

        await next();
    }
}
