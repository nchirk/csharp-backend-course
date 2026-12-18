using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace StudentRazorPages.Authorization;

public class StaffOrAdminHandler : AuthorizationHandler<StaffOrAdminRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, 
        StaffOrAdminRequirement requirement)
    {
        // 1. Если пользователь имеет роль Admin — сразу пропускаем
        if (context.User.IsInRole("Admin"))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        // 2. Иначе проверяем логин из ClaimTypes.Name
        var login = context.User.FindFirst(ClaimTypes.Name)?.Value;
        if (!string.IsNullOrEmpty(login) && 
            login.StartsWith(requirement.AllowedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}