using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using StudentApi.Data.Entities;

namespace StudentRazorPages.Helpers;

public static class AuthHelper
{
    public static async Task SignInUserAsync(HttpContext httpContext, User user)
    {
        // Формируем утверждения (Claims) о пользователе
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Login),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("FullName", user.FullName),
            new Claim("Department", user.Department)
        };

        // Создаем удостоверение и владельца
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        // Шифруем principal и отправляем браузеру заголовок Set-Cookie
        await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    }
}