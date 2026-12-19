using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;

namespace StudentRazorPages.Filters;

public class PageTimingFilter : Attribute, IAsyncPageFilter
{
    private readonly ILogger<PageTimingFilter> _logger;

    public PageTimingFilter(ILogger<PageTimingFilter> logger)
    {
        _logger = logger;
    }
    
    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context)
    {
        return Task.CompletedTask;
    }

    public async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        var pageName = context.ActionDescriptor.DisplayName;
        var handlerName = context.HandlerMethod?.Name ?? "Unknown";

        // ДО выполнения обработчика страницы
        var stopwatch = Stopwatch.StartNew();
        _logger.LogInformation($"--> [Filter] Старт страницы {pageName} (метод {handlerName})");

        // Передаем управление самой странице (выполняется OnGetAsync / OnPostAsync)
        await next();

        // ПОСЛЕ выполнения обработчика страницы
        stopwatch.Stop();
        _logger.LogInformation($"<-- [Filter] Страница {pageName} отработала за {stopwatch.ElapsedMilliseconds} мс");
    }
}