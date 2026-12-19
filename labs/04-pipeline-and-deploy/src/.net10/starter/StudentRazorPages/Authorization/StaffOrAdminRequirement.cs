namespace StudentRazorPages.Authorization;

using Microsoft.AspNetCore.Authorization;

public class StaffOrAdminRequirement : IAuthorizationRequirement
{
    public string AllowedPrefix { get; }

    public StaffOrAdminRequirement(string allowedPrefix)
    {
        AllowedPrefix = allowedPrefix;
    }
}