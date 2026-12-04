using System.Diagnostics;

namespace StudentRazorPages.Middleware;

public class RequestTimingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestTimingMiddleware> _logger;

    public RequestTimingMiddleware(RequestDelegate next, ILogger<RequestTimingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // 1. Логика на входе
        var stopwatch = Stopwatch.StartNew();
        _logger.LogInformation("--> Входящий запрос: {Method} {Path}", 
            context.Request.Method, 
            context.Request.Path);

        // 2. Передача эстафеты следующему Middleware
        await _next(context);

        // 3. Логика на обратном пути
        stopwatch.Stop();
        _logger.LogInformation("<-- Ответ готов: статус {StatusCode} за {Elapsed} мс", 
            context.Response.StatusCode, 
            stopwatch.ElapsedMilliseconds);
    }
}