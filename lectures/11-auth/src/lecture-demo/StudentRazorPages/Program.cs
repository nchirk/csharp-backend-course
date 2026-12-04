using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using StudentApi.Data.Data;
using StudentApi.Data.Services;
using StudentRazorPages.Authorization;
using StudentRazorPages.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString)); // options.UseSqlite("Data Source=students.db"));

builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<IGroupService, GroupService>();
builder.Services.AddScoped<IStudyProgramService, StudyProgramService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.ExpireTimeSpan = TimeSpan.FromDays(7); // Срок жизни куки
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("CanEditStudent", policy =>
        policy.Requirements.Add(new StaffOrAdminRequirement("staff_")));
    options.AddPolicy("CanDeleteStudent", policy =>
        policy.Requirements.Add(new StaffOrAdminRequirement("staff_")));
});

builder.Services.AddSingleton<IAuthorizationHandler, StaffOrAdminHandler>();

// Add services to the container.
builder.Services.AddRazorPages();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var userService = scope.ServiceProvider.GetRequiredService<IUserService>();
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    
    // Если админа еще нет в базе — создаем его
    if (!context.Users.Any(u => u.Login == "admin"))
    {
        var admin = await userService.RegisterAsync("admin", "123456", "Главный Администратор");
        if (admin != null)
        {
            admin.Role = "Admin";
            await context.SaveChangesAsync();
        }
    }
}

// Configure the HTTP request pipeline.

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

//app.UseMiddleware<RequestTimingMiddleware>();
app.UseRequestTiming();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapRazorPages()
    .WithStaticAssets();

app.Run();
