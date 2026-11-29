using Microsoft.EntityFrameworkCore;
using StudentApi.Data.Data;
using StudentApi.Data.Services;
using StudentRazorPages.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString)); // options.UseSqlite("Data Source=students.db"));

builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<IGroupService, GroupService>();
builder.Services.AddScoped<IStudyProgramService, StudyProgramService>();

// Add services to the container.
builder.Services.AddRazorPages();

var app = builder.Build();

// Configure the HTTP request pipeline.

//Uncomment to play with pipeline setup
//PipelineSetupDemo(app);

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

app.UseAuthorization();

app.MapStaticAssets();

app.MapRazorPages()
    .WithStaticAssets();

app.Run();




// Helper method to play with pipeline setup
void PipelineSetupDemo(WebApplication webApplication)
{
    webApplication.Use(async (context, next) =>
    {
        await context.Response.WriteAsync("--> Middleware 1 started.\r\n");
        await next();
        await context.Response.WriteAsync("<-- Middleware 1 finished.\r\n");
    });

    webApplication.Use(async (context, next) =>
    {
        await context.Response.WriteAsync("--> Middleware 2 started.\r\n");
        await next();
        await context.Response.WriteAsync("<-- Middleware 2 finished.\r\n");
    });

    webApplication.Map("/secret", async secretApp =>
    {
        secretApp.Run(async context =>
        {
            await context.Response.WriteAsync("Tsss!\r\n");
        });
    });

    webApplication.Run(async context => await context.Response.WriteAsync("Hello Students!\r\n"));
}