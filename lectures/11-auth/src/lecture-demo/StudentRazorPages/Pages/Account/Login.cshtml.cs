using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StudentApi.Data.Services;
using StudentRazorPages.Helpers;

namespace StudentRazorPages.Account;

public class Login : PageModel
{
    private readonly IUserService _userService;

    public Login(IUserService userService) => _userService = userService;

    [BindProperty]
    public LoginInput Input { get; set; } = new();

    public class LoginInput
    {
        [Required(ErrorMessage = "Введите логин")]
        public string Login { get; set; } = string.Empty;

        [Required(ErrorMessage = "Введите пароль")]
        public string Password { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var user = await _userService.ValidateCredentialsAsync(Input.Login, Input.Password);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Неверный логин или пароль");
            return Page();
        }

        await AuthHelper.SignInUserAsync(HttpContext, user);

        return RedirectToPage("/Students/Index");
    }
}