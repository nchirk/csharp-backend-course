using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StudentApi.Data.Services;
using StudentRazorPages.Helpers;

namespace StudentRazorPages.Account;

public class Register : PageModel
{
    private readonly IUserService _userService;

    public Register(IUserService userService) => _userService = userService;

    [BindProperty]
    public RegisterInput Input { get; set; } = new();

    public class RegisterInput
    {
        [Required(ErrorMessage = "Введите ФИО")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "ФИО должно быть от 3 до 100 символов")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Придумайте логин")]
        [MinLength(3, ErrorMessage = "Логин должен содержать минимум 3 символа")]
        public string Login { get; set; } = string.Empty;

        [Required(ErrorMessage = "Введите пароль")]
        [MinLength(6, ErrorMessage = "Пароль должен быть не короче 6 символов")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Повторите пароль")]
        [Compare(nameof(Password), ErrorMessage = "Пароли не совпадают")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var user = await _userService.RegisterAsync(Input.Login, Input.Password, Input.FullName);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Пользователь с таким логином уже существует");
            return Page();
        }

        // Автоматически логиним пользователя сразу после создания аккаунта
        await AuthHelper.SignInUserAsync(HttpContext, user);

        return RedirectToPage("/Students/Index");
    }
}
