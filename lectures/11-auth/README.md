# Лекция 11 — Аутентификация и авторизация

**Цели занятия**:
- Понять отличие аутентификации и авторизации;
- Научиться настраивать простую Cookie Authentication в ASP.NET Core;
- Научиться настраивать правила авторизации через атрибуты, роли и собственные политики (`Policy`);
- Обзорно познакомиться с альтернативными способами аутентификации в production-приложениях.
## 1. Аутентификация и авторизация: определение, отличия

- **Аутентификация (Authentication — «Кто ты?»)**: процесс проверки подлинности пользователя (например, по логину и паролю). В результате система устанавливает личность пользователя.
- **Авторизация (Authorization — «Что тебе можно?»)**: процесс проверки прав доступа уже аутентифицированного пользователя к определенным ресурсам или действиям (например, доступ к админ-панели только для роли `Admin`).

> _Примеры:
> 
> 1. Колледж, университет: Аутентификация — проверка личности по карте/студенческому, авторизация — пропуск в здание, для преподавателей пропуск в учительскую.  
> 
> 2. Аэропорт: Аутентификация — проверка личности по паспорту, авторизация — разрешение пройти в зону вылета.

Иногда встречаются сокращения **AuthN** (**Auth**enticatio**N**) и **AuthZ** (**Auth**ori**Z**ation). 

## 2. Аутентификация

### Теория

#### 1. Модель личности: Claims, Identity и Principal

В ASP.NET Core пользователь описывается не просто строкой с именем, а набором утверждений (утверждения о личности):

- **Claim (Утверждение)**: пара «ключ — значение», описывающая одно свойство пользователя (например: `Name: "ivanov"`, `Role: "Student"`, `Group: "ИС-21"`).
- **ClaimsIdentity (Удостоверение)**: набор утверждений (Claims), полученных одним способом (например, через вход по кукам). Аналог одного документа (паспорта или водительских прав).
- **ClaimsPrincipal (Владелец/Пользователь)**: сам пользователь, который может иметь несколько удостоверений (`ClaimsIdentity`). В коде Razor Pages он доступен через свойство `HttpContext.User` или просто `User`.

---

#### 2. Как работает Cookie Authentication

HTTP — протокол без сохранения состояния (stateless). Сервер забывает клиента сразу после отправки ответа. Чтобы не вводить пароль при каждом клике, придумали сессионные куки:

1. **Вход (Login):** Пользователь отправляет форму с логином и паролем.
2. **Выдача пропуска:** Сервер проверяет пароль, собирает `ClaimsPrincipal`, **шифрует** его в строку и отправляет браузеру в HTTP-заголовке `Set-Cookie`.
3. **Хранение:** Браузер сохраняет эту куку у себя.
4. **Последующие запросы:** При переходе на любую страницу браузер _автоматически_ прикрепляет заголовок `Cookie` к запросу.
5. **Расшифровка (Middleware):** В дело вступает `UseAuthentication()`. Он перехватывает куку, расшифровывает её, восстанавливает `ClaimsPrincipal` и кладет его в `HttpContext.User`. Дальше конвейер идет в `UseAuthorization()`, который сверяет данные из `HttpContext.User` с требованиями страницы.

> ***Историческая справка: cookie + session.***
> *Раньше в классических веб-фреймворках кука работала как «номерок в гардеробе» — в ней лежал только `SessionId`, а данные о пользователе хранились в оперативной памяти конкретного сервера (Session). В современном ASP.NET Core от этого отказались ради масштабируемости и надежности: в облаках с несколькими серверами память одного сервера недоступна другому, а при любом перезапуске или обновлении приложения память очищается и всех пользователей разлогинивает. Поэтому сейчас используется **Stateless-подход**: кука работает как «заламинированный пропуск» — данные пользователя (`Claims`) криптографически шифруются ключом сервера и хранятся прямо внутри самой куки, освобождая сервер от необходимости помнить состояние каждого клиента.*

---

#### 3. Настройка Middleware (конвейер обработки запросов)

Для работы аутентификации и авторизации в `Program.cs` необходимо зарегистрировать сервисы и правильно выстроить компоненты Middleware:

**1. Регистрация сервисов (до `builder.Build()`):**

```csharp
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login"; // Куда перенаправить неавторизованного пользователя
        options.AccessDeniedPath = "/Account/AccessDenied"; // Если не хватает прав
    });
builder.Services.AddAuthorization();
```

**2. Подключение в конвейер (после `builder.Build()`):**

```csharp
app.UseRouting();

app.UseAuthentication(); // 1. Сначала определяем, КТО пришел (читаем куку, заполняем HttpContext.User)
app.UseAuthorization();  // 2. Затем проверяем, МОЖНО ли ему на эту страницу

app.MapRazorPages();
```


> _ВАЖНО:_ Порядок строгий! `UseAuthentication()` всегда должен идти **перед** `UseAuthorization()`, и оба они должны находиться между `UseRouting()` и `MapRazorPages()`.

---

4. Безопасное хранение паролей: Хэширование и «Соль»

- **Почему нельзя хранить пароли в открытом виде**: при утечке базы данных злоумышленники получат доступ ко всем аккаунтам.
- **Хэширование**: одностороннее преобразование пароля в строку фиксированной длины (хэш). Восстановить исходный пароль из хэша математически невозможно — при входе система хэширует введенный пароль и сравнивает два хэша.
- **Соль (Salt)**: случайная строка, которая добавляется к паролю перед хэшированием. Она защищает от атак по радужным таблицам (заранее сгенерированным базам хэшей) и гарантирует, что у двух пользователей с одинаковым паролем в БД будут разные хэши.
- **В ASP.NET Core**: для этого используется встроенный класс (работает на базе алгоритма PBKDF2 с автоматической генерацией соли).

### Практика: реализация cookie-аутентификации в ASP.NET Core Razor Pages

Добавим в наш солюшен (`StudentApi.Data` + `StudentRazorPages`) полноценный цикл аутентификации: регистрацию с хэшированием паролей, вход в систему, выход и отображение данных текущего пользователя в шапке сайта.

---

Шаг 1. Подготовка слоя данных (`StudentApi.Data`)

1.1. Установка NuGet-пакета

Чтобы использовать встроенный в ASP.NET Core криптографический хэшер паролей, установите в проект **`StudentApi.Data`** пакет:

- `Microsoft.Extensions.Identity.Core`

_(В проект `StudentRazorPages` ничего дополнительно устанавливать не нужно — поддержка Cookie Auth уже входит в состав `Microsoft.NET.Sdk.Web`)._

1.2. Сущность `User` и обновление `AppDbContext`

Создайте класс `User` в папке `StudentApi.Data/Entities`:

```csharp
namespace StudentApi.Data.Entities;

public class User
{
    public int Id { get; set; }
    public string Login { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = "Student"; // Пригодится в следующем блоке для авторизации
}
```

Добавьте новое свойство `DbSet` в контекст базы данных (`AppDbContext`):

```csharp
public DbSet<User> Users { get; set; }
```

_(Опционально в методе `AppDbContext.OnModelCreating` или отдельном классе `Data/Configurations/UserConfigration.cs` можно запретить дубликаты логинов на уровне БД: )._

```csharp
modelBuilder.Entity<User>().HasIndex(u => u.Login).IsUnique();
```

1.3. Создание и применение миграции

Выполните команды в терминале из корневой папки решения:

```bash
dotnet ef migrations add AddUsersTable --project StudentApi.Data --startup-project StudentRazorPages
dotnet ef database update --project StudentApi.Data --startup-project StudentRazorPages
```

---

Шаг 2. Сервис пользователей с хэшированием паролей (`StudentApi.Data`)

Пароли никогда не хранятся в открытом виде. Класс сам генерирует криптографическую «соль» и зашивает её внутрь итоговой строки хэша.

**`StudentApi.Data/Services/IUserService.cs`:**

```csharp
using StudentApi.Data.Entities;

namespace StudentApi.Data.Services;

public interface IUserService
{
    Task<User?> RegisterAsync(string login, string password, string fullName);
    Task<User?> ValidateCredentialsAsync(string login, string password);
}
```

**`StudentApi.Data/Services/UserService.cs`:**

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentApi.Data.Entities;

namespace StudentApi.Data.Services;

public class UserService : IUserService
{
    private readonly AppDbContext _context;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public UserService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<User?> RegisterAsync(string login, string password, string fullName)
    {
        if (await _context.Users.AnyAsync(u => u.Login == login))
            return null;

        var user = new User
        {
            Login = login,
            FullName = fullName,
            Role = "Student"
        };

        user.PasswordHash = _passwordHasher.HashPassword(user, password);

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        return user;
    }

    public async Task<User?> ValidateCredentialsAsync(string login, string password)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Login == login);
        if (user == null)
            return null;

        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        
        return result == PasswordVerificationResult.Success ? user : null;
    }
}
```

---

Шаг 3. Настройка конвейера запросов (`StudentRazorPages/Program.cs`)

Зарегистрируйте `IUserService` в DI-контейнере, подключите схему аутентификации через куки и добавьте Middleware в конвейер.

```csharp
using Microsoft.AspNetCore.Authentication.Cookies;
using StudentApi.Data.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

// Регистрация сервисов
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<IUserService, UserService>();

// 1. Настройка Cookie-аутентификации
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.ExpireTimeSpan = TimeSpan.FromDays(7); // Срок жизни куки
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// 2. Включаем Middleware аутентификации (строго после UseRouting и до MapRazorPages!)
app.UseAuthentication();

app.MapRazorPages();

app.Run();
```

---

Шаг 4. Вспомогательный класс для выдачи куки (`StudentRazorPages`)

Чтобы не дублировать сборку `ClaimsPrincipal` на страницах входа и регистрации (принцип DRY), вынесите логику создания сессии в отдельный класс **`StudentRazorPages/Helpers/AuthHelper.cs`**:

```csharp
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
            new Claim("FullName", user.FullName)
        };

        // Создаем удостоверение и владельца
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        // Шифруем principal и отправляем браузеру заголовок Set-Cookie
        await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    }
}
```

---

Шаг 5. Страницы аккаунта (`StudentRazorPages/Pages/Account/`)

Создайте папку `Account` внутри `Pages` и добавьте три страницы: `Register`, `Login` и `Logout`.

> **Важно про безопасность и архитектуру:**
> 
> 1. Для привязки данных форм используются отдельные классы `RegisterInput` и `LoginInput` (паттерн _InputModel_), а не сущность БД `User`. Это защищает от уязвимости _Overposting_ (подмены полей вроде `Role` при отправке формы).
> 2. Валидация работает на двух уровнях: мгновенно в браузере (через `_ValidationScriptsPartial`) и обязательно повторно на сервере (`if (!ModelState.IsValid)`).

5.1. Регистрация с автоматическим входом

**`Pages/Account/Register.cshtml`:**

```html
@page
@model StudentRazorPages.Pages.Account.Register
@{
    ViewData["Title"] = "Регистрация";
}

<div class="row justify-content-center">
    <div class="col-md-5">
        <h2>Регистрация</h2>
        <form method="post">
            <div asp-validation-summary="ModelOnly" class="text-danger mb-3"></div>
            
            <div class="mb-3">
                <label asp-for="Input.FullName" class="form-label">ФИО</label>
                <input asp-for="Input.FullName" class="form-control" placeholder="Иванов Иван Иванович" />
                <span asp-validation-for="Input.FullName" class="text-danger"></span>
            </div>

            <div class="mb-3">
                <label asp-for="Input.Login" class="form-label">Логин</label>
                <input asp-for="Input.Login" class="form-control" />
                <span asp-validation-for="Input.Login" class="text-danger"></span>
            </div>

            <div class="mb-3">
                <label asp-for="Input.Password" class="form-label">Пароль</label>
                <input asp-for="Input.Password" type="password" class="form-control" />
                <span asp-validation-for="Input.Password" class="text-danger"></span>
            </div>

            <div class="mb-3">
                <label asp-for="Input.ConfirmPassword" class="form-label">Подтверждение пароля</label>
                <input asp-for="Input.ConfirmPassword" type="password" class="form-control" />
                <span asp-validation-for="Input.ConfirmPassword" class="text-danger"></span>
            </div>
            
            <button type="submit" class="btn btn-success w-100">Зарегистрироваться</button>
        </form>
    </div>
</div>

@section Scripts {
    <partial name="_ValidationScriptsPartial" />
}
```

**`Pages/Account/Register.cshtml.cs`:**

```csharp
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StudentApi.Data.Services;
using StudentRazorPages.Helpers;

namespace StudentRazorPages.Pages.Account;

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
```

5.2. Вход в систему

**`Pages/Account/Login.cshtml`:**

```html
@page
@model StudentRazorPages.Pages.Account.Login
@{
    ViewData["Title"] = "Вход";
}

<div class="row justify-content-center">
    <div class="col-md-4">
        <h2>Вход в систему</h2>
        <form method="post">
            <div asp-validation-summary="ModelOnly" class="text-danger mb-3"></div>

            <div class="mb-3">
                <label asp-for="Input.Login" class="form-label">Логин</label>
                <input asp-for="Input.Login" class="form-control" />
                <span asp-validation-for="Input.Login" class="text-danger"></span>
            </div>

            <div class="mb-3">
                <label asp-for="Input.Password" class="form-label">Пароль</label>
                <input asp-for="Input.Password" type="password" class="form-control" />
                <span asp-validation-for="Input.Password" class="text-danger"></span>
            </div>

            <button type="submit" class="btn btn-primary w-100">Войти</button>
        </form>
    </div>
</div>

@section Scripts {
    <partial name="_ValidationScriptsPartial" />
}
```

**`Pages/Account/Login.cshtml.cs`:**

```csharp
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StudentApi.Data.Services;
using StudentRazorPages.Helpers;

namespace StudentRazorPages.Pages.Account;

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
```

5.3. Выход из системы

Выход всегда оформляется через `POST`-запрос (форму), чтобы защитить пользователя от CSRF-атак через сторонние ссылки или теги .

**`Pages/Account/Logout.cshtml`:**

```html
@page
@model StudentRazorPages.Pages.Account.Logout
```

**`Pages/Account/Logout.cshtml.cs`:**

```csharp
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace StudentRazorPages.Pages.Account;

public class Logout : PageModel
{
    public async Task<IActionResult> OnPostAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage("/Students/Index");
    }
}
```

---

Шаг 6. Отображение профиля в шапке (`Pages/Shared/_Layout.cshtml`)

Добавьте в после основного списка ссылок блок проверки статуса пользователя через встроенное свойство `User`:

```html
<ul class="navbar-nav ms-auto">
    @if (User.Identity?.IsAuthenticated == true)
    {
        <li class="nav-item d-flex align-items-center me-3">
            <span class="navbar-text text-dark">
                👤 <strong>@(User.FindFirst("FullName")?.Value ?? User.Identity.Name)</strong>
                <span class="badge bg-info text-dark ms-1">
                    @User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value
                </span>
            </span>
        </li>
        <li class="nav-item">
            <form method="post" asp-page="/Account/Logout">
                <button type="submit" class="btn btn-outline-danger btn-sm">Выйти</button>
            </form>
        </li>
    }
    else
    {
        <li class="nav-item me-2">
            <a class="btn btn-outline-primary btn-sm" asp-page="/Account/Login">Вход</a>
        </li>
        <li class="nav-item">
            <a class="btn btn-primary btn-sm" asp-page="/Account/Register">Регистрация</a>
        </li>
    }
</ul>
```

---

Шаг 7. Проверяем работу

1. **Проверка валидации:** Попробуйте отправить пустую форму регистрации или ввести несовпадающие пароли — убедитесь, что срабатывают сообщения об ошибках без перезагрузки страницы.
2. **Регистрация и БД:** Зарегистрируйте нового пользователя. Убедитесь, что произошел автоматический вход и редирект на `/Students/Index`, а в таблице `Users` базы данных в поле `PasswordHash` записана длинная зашифрованная строка.
3. **Инспекция куки:** Откройте DevTools (`F12` → `Application` → `Cookies`). Найдите куку `.AspNetCore.Cookies`, обратите внимание на её зашифрованное значение и флаг `HttpOnly` (защита от чтения через JavaScript).
4. **Работа сессии:** Перейдите на страницы `Details` или `Update` — ФИО и роль в шапке сохраняются без повторных обращений к таблице `Users`, так как `app.UseAuthentication()` при каждом запросе расшифровывает куку и заполняет `HttpContext.User`.
5. **Выход:** Нажмите кнопку «Выйти» и убедитесь, что кука `.AspNetCore.Cookies` удалена из браузера, а в шапке снова отображаются кнопки «Вход» и «Регистрация».

## 3. Авторизация

Если аутентификация отвечает на вопрос _«Кто ты?»_ (проверка паспорта), то авторизация отвечает на вопрос _«Что тебе можно делать?»_ (проверка прав доступа). В ASP.NET Core авторизация полностью отделена от аутентификации и опирается исключительно на универсальный объект `HttpContext.User` (`ClaimsPrincipal`).
### Теория

#### 1. Независимость авторизации от способа входа

Механизм авторизации в ASP.NET Core работает по принципу **«черного ящика» на входе**:

- Модулю авторизации **абсолютно всё равно**, как именно пользователь вошел в систему: через Cookie, JWT-токен, Google OAuth или сертификат.
- Единственное, на что смотрит авторизация — это заполненный объект `HttpContext.User` и список его утверждений (`Claims`), который подготовил предыдущий Middleware (`UseAuthentication`).
- Благодаря этому вы можете поменять способ аутентификации в проекте (например, переехать с Cookie на JWT), но **ни строчки не менять в правилах доступа** на страницах и контроллерах.

---

#### 2. Настройка авторизации в `Program.cs`

Для включения авторизации в приложении делаются два шага:

1. **Регистрация сервисов (в секции `builder.Services`):**
    
    ```csharp
    builder.Services.AddAuthorization(options => 
    {
        // Здесь настраиваются политики доступа (разберем ниже)
    });
    ```
    
    _(Примечание: метод `AddRazorPages()` вызывает `AddAuthorization()` под капотом автоматически, но явный вызов делает код прозрачнее и нужен для настройки политик)._
    
2. **Подключение Middleware в конвейер запросов:**
    
    ```csharp
    app.UseRouting();
    
    app.UseAuthentication(); // 1. Сначала понимаем, КТО пришел (заполняем HttpContext.User)
    app.UseAuthorization();  // 2. Затем проверяем, МОЖНО ли ему туда, куда он идет
    
    app.MapRazorPages();     // 3. Только теперь запускаем код самой страницы
    ```
    
    **Важно:** Если поменять `UseAuthentication()` и `UseAuthorization()` местами, система всегда будет считать пользователя анонимным, так как проверка прав сработает до расшифровки куки.

---

#### 3. Способы ограничения доступа: Атрибуты и Конвенции

В ASP.NET Core Razor Pages управлять доступом к страницам можно двумя способами: **точечно через атрибуты** в коде самой страницы или **централизованно через конвенции (соглашения)** при настройке приложения в `Program.cs`.

**Способ 1. Декларативный (через атрибуты над `PageModel`)**

Это самый наглядный способ: вы вешаете атрибут `[Authorize]` прямо на класс модели конкретной страницы.

```csharp
[Authorize] // Закрывает доступ к этой конкретной странице для анонимов
public class EditModel : PageModel
{
    // ...
}
```

- **Что происходит при попытке входа без прав:**
    - **Анонимный пользователь** получает статус `401 Unauthorized` → Cookie-схема перехватывает его и делает редирект (`302`) на `LoginPath` (`/Account/Login?ReturnUrl=...`).
    - **Аутентифицированный пользователь без нужных прав** (например, роль не совпала) получает статус `403 Forbidden` → редирект на `AccessDeniedPath` (`/Account/AccessDenied`).

> **Важная особенность Razor Pages:** Атрибут `[Authorize]` можно вешать **только на класс `PageModel` целиком**. Повесить его на отдельный метод-обработчик (`OnGet` или `OnPost`) **нельзя** — фреймворк просто проигнорирует такой атрибут.


**Способ 2. Централизованный (через конвенции в `Program.cs`)**

Когда в проекте десятки страниц, вешать `[Authorize]` на каждый файл неудобно — легко забыть один из них и оставить «дыру» в безопасности. В Razor Pages эту проблему решают **конвенции маршрутизации** (`options.Conventions`), которые настраиваются в одном месте — в `Program.cs`:

```csharp
builder.Services.AddRazorPages(options =>
{
    // 1. Закрыть конкретную страницу
    options.Conventions.AuthorizePage("/Student/Create");

    // 2. Закрыть целую папку со всеми вложенными страницами
    options.Conventions.AuthorizeFolder("/Student");

    // 3. Закрыть папку с требованием конкретной роли или политики
    options.Conventions.AuthorizeFolder("/Admin", "AdminOnlyPolicy");
});
```


**Способ 3. Глобальный запрет («Закрыто всё, что не разрешено»)**

В корпоративных системах (например, внутренний портал вуза или CRM) часто действует принцип **Secure by Default**: весь сайт целиком закрыт от посторонних глаз, а открытыми остаются только пара публичных страниц.

Настроить это можно через `FallbackPolicy` в `Program.cs`:

```csharp
builder.Services.AddAuthorization(options =>
{
    // Требуем, чтобы пользователь был залогинен НА ЛЮБОЙ странице сайта по умолчанию
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
```


Зачем в этом случае жизненно важен `[AllowAnonymous]`?

Если вы закрыли весь сайт через `FallbackPolicy` (или закрыли всю папку `/Account` через `AuthorizeFolder`), система заблокирует доступ **даже к страницам `/Account/Login` и `/Account/Register`**!

Возникнет бесконечный цикл перенаправлений (`ERR_TOO_MANY_REDIRECTS`):

1. Аноним заходит на сайт → система редиректит его на `/Account/Login`.
2. Страница `/Account/Login` тоже закрыта → система снова редиректит его на `/Account/Login`... и так до сбоя браузера.

Чтобы разорвать этот круг и сделать исключение из строгих правил, используется атрибут **`[AllowAnonymous]`** («белый билет»):

```csharp
[AllowAnonymous] // Отменяет действие глобальной политики или AuthorizeFolder для этой страницы
public class LoginModel : PageModel
{
    // Теперь сюда может зайти даже неавторизованный пользователь
}
```

_(Аналогично работает метод `options.Conventions.AllowAnonymousToPage("/Index")` в `Program.cs`)._

---

#### 4. Три уровня эволюции авторизации

Разберем, как усложнялись требования к безопасности и какие инструменты для этого предлагает ASP.NET Core.

**Уровень 1: Простая проверка входа (`[Authorize]`)**

Самый базовый сценарий: _«Пускаем любого, у кого есть аккаунт, остальных — на страницу входа»_.

- Под капотом проверяется одно условие: `User.Identity?.IsAuthenticated == true`.
- **Пример:** Просмотр списка студентов или редактирование своего профиля.

**Уровень 2: Авторизация на основе ролей (`[Authorize(Roles = "...")]`)**

Когда пользователей становится много, их делят на группы (роли): `Student`, `Teacher`, `Admin`.

- **Важный инсайт:** В ASP.NET Core **роль — это не магия, а обычный `Claim`** с типом `ClaimTypes.Role`. Когда мы при логине добавили `new Claim(ClaimTypes.Role, "Admin")`, система автоматически научилась работать с ролями.
- **Синтаксис:**
    - `[Authorize(Roles = "Admin")]` — пускать только админов.
    - `[Authorize(Roles = "Admin, Teacher")]` — логическое **ИЛИ** (хватит любой из указанных ролей).
    - Два атрибута друг под другом:
        ```csharp
        [Authorize(Roles = "Admin")]
        [Authorize(Roles = "HR")]
        ```
        работают как логическое **И** (нужны обе роли сразу).

Почему ролей перестало хватать?

Представьте реальные бизнес-требования:

1. _«Удалять студентов может только Admin, ИЛИ преподаватель со стажем работы больше 5 лет»._
2. _«Просматривать оценки может пользователь старше 18 лет, у которого подтвержден Email»._
3. _«Редактировать карточку студента может только сам этот студент (владелец записи)»._

Описывать такие условия через роли превращается в ад: пришлось бы плодить десятки искусственных ролей вроде `TeacherOver5YearsWithVerifiedEmail`. Поэтому в ASP.NET Core главным стандартом стала **авторизация на основе политик (Policy-Based Authorization)**.

**Уровень 3: Авторизация на основе политик (Policy-Based)**

**Политика (Policy)** — это именованный набор правил (требований), которым должен соответствовать пользователь. На странице мы больше не пишем конкретные роли, а указываем имя политики: `[Authorize(Policy = "CanDeleteStudent")]`.

Простые политики (проверка наличия Claim)

Настраиваются прямо в `Program.cs`:

```csharp
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("OnlyItDepartment", policy =>
        policy.RequireClaim("Department", "IT", "SoftwareEngineering"));
});
```

Сложные политики: Связка `Requirement` + `Handler`

Когда нужна произвольная C#-логика (вычисления, сравнение дат, запрос в базу данных), политика строится из двух компонентов:

1. **`IAuthorizationRequirement` (Требование — «ЧТО проверяем?»):**  
    Простой класс с данными/параметрами правила. Логики в нем нет.  
    _Пример:_ `MinimumAgeRequirement(int MinimumAge)` — требование минимального возраста.
2. **(Обработчик — «КАК проверяем?»):**  
    Класс с методом `HandleRequirementAsync`, который берет данные из `context.User` (клеймы), сверяет их с `requirement` и выносит вердикт:
    - `context.Succeed(requirement)` — проверка пройдена!
    - Если условие не выполнено — метод просто завершается (или вызывает `context.Fail()`), и доступ закрывается.

**Схема взаимодействия компонентов:**
```ASCII
[Authorize(Policy = "AdultOnly")]
               │
               ▼
   Политика "AdultOnly" (Program.cs)
               │
               ▼
   Requirement (MinimumAge = 18) ──────► Передается в ──────► Handler (читает Claim "BirthDate",
                                                               считает возраст, вызывает Succeed)
```

При проверке MinimumAgeRequirement автоматически будут вызваны все Handler-ы из DI, которые на него сослались.

**Регистрация в `Program.cs`:**

```csharp
// 1. Описываем политику
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdultOnly", policy =>
        policy.Requirements.Add(new MinimumAgeRequirement(18)));
});

// 2. Регистрируем обработчик в DI-контейнере
builder.Services.AddSingleton<IAuthorizationHandler, MinimumAgeHandler>();
```

_(Если обработчику нужен доступ к БД через `AppDbContext`, его регистрируют через `AddScoped`)._

### Практика: настройка правил авторизации

Исходная точка: у нас уже работают регистрация, вход и выход (`Cookie Auth`), а в таблице `Users` есть поле `Role` (по умолчанию `"Student"`), которое при входе записывается в `ClaimTypes.Role`.

**Что нужно сделать:**

1. Закрыть просмотр деталей и редактирование студентов от анонимных пользователей.
2. Разрешить удаление студентов только администраторам (`Role = "Admin"`).
3. Создать страницу ошибки доступа (`AccessDenied`).
4. Реализовать собственную политику доступа через `Requirement` и `Handler` (например, запретить удаление студентов в ночное время или разрешить только пользователям с корпоративным логином).
5. Скрывать недоступные кнопки в интерфейсе в зависимости от прав пользователя.

---

Шаг 1. Подготовка тестового администратора (`StudentApi.Data`)

При регистрации все новые пользователи получают роль `"Student"`. Чтобы протестировать ролевой доступ, добавим в БД одного администратора при старте приложения (или через `UserService`).

В `StudentApi.Data/Services/IUserService.cs` добавим метод инициализации (сидинга) или создадим админа в `Program.cs` при запуске:

```csharp
// В StudentRazorPages/Program.cs (сразу после var app = builder.Build();)
using (var scope = app.Services.CreateScope())
{
    var userService = scope.ServiceProvider.GetRequiredService<IUserService>();
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    
    // Если админа еще нет в базе — создаем его
    if (!context.Users.Any(u => u.Login == "admin"))
    {
        var admin = await userService.RegisterAsync("admin", "admin123", "Главный Администратор");
        if (admin != null)
        {
            admin.Role = "Admin";
            await context.SaveChangesAsync();
        }
    }
}
```
---

Шаг 2. Создание кастомной политики (`Requirement` + `Handler`)

Реализуем продвинутый сценарий из теории: пусть редактировать данные студентов (`Update`) могут только пользователи, чей логин начинается с определенного префикса (например, `"staff_"` или `"admin"`), либо те, кто имеет роль `"Admin"`.

Создайте папку **`StudentRazorPages/Authorization`** и добавьте два файла.

2.1. Требование (`StaffOrAdminRequirement.cs`)

```csharp
using Microsoft.AspNetCore.Authorization;

namespace StudentRazorPages.Authorization;

public class StaffOrAdminRequirement : IAuthorizationRequirement
{
    public string AllowedPrefix { get; }

    public StaffOrAdminRequirement(string allowedPrefix)
    {
        AllowedPrefix = allowedPrefix;
    }
}
```

2.2. Обработчик (`StaffOrAdminHandler.cs`)

```csharp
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
```

---

Шаг 3. Настройка сервисов и конвейера (`StudentRazorPages/Program.cs`)

Обновляем `Program.cs`: добавляем путь к странице отказа в доступе (`AccessDeniedPath`), регистрируем политику, обработчик и включаем `app.UseAuthorization()`.

```csharp
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using StudentRazorPages.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

// ... регистрация DbContext, IStudentService, IUserService ...

// 1. Настройка Cookie-аутентификации
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied"; // Куда редиректить при 403 Forbidden
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
    });

// 2. Настройка политик авторизации
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("CanEditStudent", policy =>
        policy.Requirements.Add(new StaffOrAdminRequirement("staff_")));
});

// Регистрируем наш обработчик политики в DI
builder.Services.AddSingleton<IAuthorizationHandler, StaffOrAdminHandler>();

var app = builder.Build();

// ... (код сидинга админа из Шага 1) ...

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// 3. Строгий порядок Middleware: сначала КТО, потом ЧТО МОЖНО
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

app.Run();
```

---

Шаг 4. Страница отказа в доступе (`Pages/Account/AccessDenied.cshtml`)

Когда обычный студент попытается зайти на страницу удаления (или наберет её адрес вручную в строке браузера), система перенаправит его сюда.

**`Pages/Account/AccessDenied.cshtml`:**

```html
@page
@model StudentRazorPages.Pages.Account.AccessDenied
@{
    ViewData["Title"] = "Доступ запрещен";
}

<div class="alert alert-danger mt-4" role="alert">
    <h4 class="alert-heading">Доступ запрещен (Ошибка 403)</h4>
    <p>У вашей учетной записи недостаточно прав для просмотра этой страницы или выполнения данного действия.</p>
    <hr>
    <a asp-page="/Students/Index" class="btn btn-outline-danger">Вернуться к списку студентов</a>
</div>
```

**`Pages/Account/AccessDenied.cshtml.cs`:**

```csharp
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace StudentRazorPages.Pages.Account;

public class AccessDenied : PageModel
{
    public void OnGet() { }
}
```

---

Шаг 5. Применение атрибутов на страницах `Pages/Student/`

Распределяем уровни доступа по CRUD-страницам:

1. **`Pages/Students/Index.cshtml.cs`** — оставляем без атрибутов (публичный список с поиском доступен даже гостям).
2. **`Pages/Student/Details.cshtml.cs`** — закрываем от анонимов (уровень 1: любой вошедший пользователь):
    
    ```csharp
    [Authorize]
    public class DetailsModel : PageModel { ... }
    ```
    
3. **`Pages/Student/Update.cshtml.cs`** — закрываем кастомной политикой (уровень 3: только `Admin` или логин `staff_*`):
    
    ```csharp
    [Authorize(Policy = "CanEditStudent")]
    public class UpdateModel : PageModel { ... }
    ```
    
4. **`Pages/Student/Delete.cshtml.cs`** — закрываем ролью (уровень 2: только `Admin`):
    
    ```csharp
    [Authorize(Roles = "Admin")]
    public class DeleteModel : PageModel { ... }
    ```

---

Шаг 6. Умный интерфейс: скрываем недоступные кнопки (`Pages/Students/Index.cshtml`)

Защищать страницы атрибутами на бэкенде обязательно, но для хорошего UX не стоит показывать пользователю кнопки, при нажатии на которые он получит ошибку `403 Not Authorized`.

В Razor-разметке страницы `Index.cshtml` можно использовать сервис `IAuthorizationService` прямо в представлении, чтобы проверять политики и роли перед отрисовкой кнопок:

```html
@page
@using Microsoft.AspNetCore.Authorization
@inject IAuthorizationService AuthorizationService
@model StudentRazorPages.Pages.Student.IndexModel

<!-- ... таблица студентов ... -->
<td>
    <!-- Кнопка Details видна всем залогиненным -->
    @if (User.Identity?.IsAuthenticated == true)
    {
        <a asp-page="./Details" asp-route-id="@student.Id" class="btn btn-sm btn-info">Подробнее</a>
    }

    <!-- Кнопка Update видна только тем, кто проходит политику CanEditStudent -->
    @if ((await AuthorizationService.AuthorizeAsync(User, "CanEditStudent")).Succeeded)
    {
        <a asp-page="./Update" asp-route-id="@student.Id" class="btn btn-sm btn-warning">Изменить</a>
    }

    <!-- Кнопка Delete видна только роли Admin -->
    @if (User.IsInRole("Admin"))
    {
        <a asp-page="./Delete" asp-route-id="@student.Id" class="btn btn-sm btn-danger">Удалить</a>
    }
</td>
```

---

Шаг 7. Проверяем работу
1. **Гость (Аноним):** Открываем `/Students/Index`. Видим только список, кнопок действий нет. Пытаемся вручную вбить в адресную строку `/Student/Details/1` → срабатывает редирект `302` на `/Account/Login?ReturnUrl=%2FStudent%2FDetails%2F1`. После входа нас автоматически возвращает на карточку студента!
2. **Обычный студент (регистрация `ivanov`):** Видит кнопку «Подробнее», но не видит «Изменить» и «Удалить». Пытаемся вручную перейти по URL `/Student/Delete/1` → видим красивую страницу `AccessDenied` (403).
3. **Сотрудник (регистрация `staff_petrov`):** Срабатывает наш `StaffOrAdminHandler` — появляется кнопка «Изменить», страница редактирования открывается, но удаление по-прежнему запрещено.
4. **Администратор (вход под `admin` / `admin123`):** Доступны все кнопки, удаление работает.

## 4. Ограничения нашей реализации и обзор альтернатив

То решение, которое мы собрали на паре (Cookie Auth + свой простой `UserService`), — отличный способ понять, как безопасность устроена под капотом. Для небольшого сайта или курсовой работы этого более чем достаточно.

Но в реальных коммерческих проектах быстро всплывают три ограничения нашего подхода:

1. **Невозможно мгновенно выгнать пользователя:** Кука живет в браузере 7 дней, и сервер не ходит в базу при каждом клике. Если админ заблокирует студента в БД, тот сможет пользоваться сайтом, пока не истечет срок куки.
2. **Нет типовых функций безопасности:** Нам пришлось бы вручную писать защиту от перебора паролей (Brute-force), восстановление забытого пароля по почте и двухфакторную аутентификацию (2FA).
3. **Не подходит для мобильных приложений и API:** Браузер умеет сам работать с куками, а вот приложение на iOS/Android или фронтенд на React — нет.

Поэтому в реальной разработке вместо «велосипедов» берут один из четырех готовых подходов.

#### 1. ASP.NET Core Identity («всё включено» от Microsoft)

Это готовая надстройка над нашей Cookie-аутентификацией. Она сама создает в базе таблицы пользователей и ролей и дает готовые классы (`UserManager`, `SignInManager`), в которых уже из коробки есть блокировка при подборе пароля, сброс пароля, подтверждение email и 2FA.

- **Когда используют:** Когда пишут классический веб-сайт с личными кабинетами и хотят хранить пользователей в своей базе, но не хотят тратить недели на написание базовой безопасности.

#### 2. JWT (JSON Web Token)

Главный стандарт для **Web API** (наш проект `StudentApi`), мобильных приложений и SPA-фронтендов (React, Vue, Angular).

- **Суть:** Вместо куки сервер после проверки пароля выдает клиенту подписанную строку — токен. При каждом запросе клиент прикладывает его в заголовок `Authorization: Bearer <токен>`. Токен нельзя подделать без секретного ключа сервера.
- **Когда используют:** Везде, где бэкенд и фронтенд разделены, или когда к серверу подключаются мобильные клиенты.

#### 3. Вход через соцсети и внешние сервисы (OAuth 2.0)

Знакомые всем кнопки **«Войти через Google / VK ID / GitHub / Госуслуги»**.

- **Суть:** Вы вообще не храните пароли пользователей у себя. Сайт перенаправляет человека на страницу провайдера, тот проверяет пароль и возвращает вашему приложению подтвержденные данные (имя, почту).
- **Когда используют:** Когда нужно максимально упростить регистрацию и снять с себя риски утечки паролей.

#### 4. Единый вход для экосистемы сервисов (SSO — Single Sign-On)

Когда у компании много разных приложений (например, в вузе: личный кабинет, расписание, библиотека, Moodle), заводить отдельный логин и пароль для каждого — неудобно.

- **Суть:** Поднимается отдельный сервис-охранник (например, **Keycloak** или **OpenIddict**), который отвечает за всех пользователей. Войдя один раз на общей странице логина, пользователь автоматически оказывается залогинен во всех сервисах компании.
- **Когда используют:** В крупных компаниях и микросервисной архитектуре.

## Итог

Что мы сегодня изучили:

- Разницу между аутентификацией («Кто ты?», статус `401`) и авторизацией («Что тебе можно?», статус `403`).
- Модель личности в ASP.NET Core: утверждения (`Claim`), удостоверение (`ClaimsIdentity`) и владельца (`ClaimsPrincipal`).
- Принцип работы Cookie Authentication (`SignInAsync`, `SignOutAsync`), хэширование паролей через и настройку `Program.cs`.
- Три уровня авторизации: простую проверку входа (`[Authorize]`), ролевой доступ (`Roles`) и политики (`Policy`) со связкой `Requirement` + `Handler`.
- Ограничение доступа через атрибуты, конвенции (`AuthorizeFolder`), глобальную политику `FallbackPolicy` и `[AllowAnonymous]`.
- Ограничения простой Cookie-аутентификации и продакшен-альтернативы (ASP.NET Core Identity, JWT, OAuth 2.0, SSO).

## ❓ Вопросы для самопроверки

1. В чем разница между аутентификацией и авторизацией, и какие коды ошибок они возвращают при отказе? _(Ответ: аутентификация проверяет, кто ты — ошибка `401`; авторизация проверяет, что тебе можно — ошибка `403`)._
2. Почему в `Program.cs` нельзя менять местами `app.UseAuthentication()` и `app.UseAuthorization()`? _(Ответ: сначала нужно расшифровать куку и понять, кто пришел, а уже потом проверять права доступа, иначе пользователь всегда будет считаться гостем)._
3. Как связаны между собой `Claim`, `ClaimsIdentity` и `ClaimsPrincipal`? _(Ответ: `Claim` — это одна строчка данных (имя, роль), `ClaimsIdentity` — сам документ (удостоверение), а `ClaimsPrincipal` — владелец документа, то есть текущий пользователь `HttpContext.User`)._
4. Зачем аутентификационной куке флаг `HttpOnly` и почему её значение выглядит как набор случайных символов? _(Ответ: `HttpOnly` не дает украсть куку через JavaScript, а шифрование защищает её от подделки — пользователь не сможет вручную поменять свою роль в браузере)._
5. Почему выход из аккаунта (`Logout`) делают через `POST`-запрос в , а не через обычную ссылку ? _(Ответ: чтобы защититься от CSRF-атак, когда сторонний сайт может незаметно разлогинить пользователя, просто подгрузив ссылку выхода в теге )._
6. Как роль пользователя устроена внутри ASP.NET Core? _(Ответ: роль — это обычный `Claim` со стандартным типом `ClaimTypes.Role`)._
7. В чем разница между `Requirement` и `Handler` при создании своей политики доступа? _(Ответ: `Requirement` хранит условие («что проверяем»), а `Handler` выполняет саму проверку («как проверяем») и вызывает `context.Succeed()`)._
8. Что случится, если закрыть весь сайт через `FallbackPolicy`, но забыть повесить `[AllowAnonymous]` на страницу входа `/Account/Login`? _(Ответ: браузер уйдет в бесконечный цикл перенаправлений, так как анонима будет снова и снова редиректить на закрытую страницу логина)._
9. Какой способ аутентификации лучше выбрать вместо кук, если вы делаете API для мобильного приложения или фронтенда на React? _(Ответ: JWT-токены, которые клиент отправляет в заголовке `Authorization: Bearer`)._

---

➡️ **Перейти к выполнению самостоятельной работы:** [Инструкция к практическому заданию (PRACTICE.md)](./PRACTICE.md)