# Лекция 10 — Middleware и фильтры в ASP.NET Core

**Цель занятия:** Понять, как HTTP-запрос проходит через приложение ASP.NET Core, научиться управлять конвейером (Pipeline) в `Program.cs`, создавать собственные Middleware и применять точечную логику с помощью фильтров в Razor Pages.

## 1. Middleware

### Теория

**Middleware (промежуточное ПО)** в ASP.NET Core — это программные компоненты, которые объединяются в конвейер обработки HTTP-запросов (Request Pipeline) и выполняются последовательно для каждого входящего запроса и исходящего ответа.

1. Что такое Middleware и как это работает?

Когда браузер или мобильное приложение отправляет HTTP-запрос на сервер ASP.NET Core, запрос не попадает сразу в контроллер или на страницу. Он проходит через цепочку фильтров и обработчиков — **конвейер запросов (Request Pipeline)**.

Каждый компонент Middleware в этом конвейере может:

1. **Обработать входящий запрос** (например, проверить заголовки, авторизацию или залогировать IP-адрес).
2. **Передать запрос дальше** следующему компоненту по цепочке (вызов делегата `next()`).
3. **Прервать цепочку (Short-circuiting)** и сразу вернуть ответ клиенту (например, если пользователь не авторизован — вернуть ошибку `401 Unauthorized`, не нагружая базу данных).
4. **Обработать исходящий ответ** на обратном пути (например, сжать данные или добавить заголовки безопасности).

> **Аналогия:** Представьте проходную завода. Охранник (Middleware 1) проверяет пропуск. Если пропуска нет — разворачивает домой (Short-circuiting). Если есть — пускает в цех (Middleware 2), где делают деталь. На выходе охранник снова проверяет, не выносит ли рабочий лишнего (обработка ответа).

Можно сказать, что компоненты middleware вкладываются друг в друга как матрёшка:
* Запрос идет **внутрь** от первого компонента к последнему (доходя до самой страницы Razor Page).
* Ответ возвращается **наружу** в обратном порядке. Каждый компонент может обработать данные *до* передачи дальше и *после* того, как отработали внутренние слои.

```text
Запрос  ──▶ [ ExceptionHandler ] ──▶ [ HttpsRedirection ] ──▶ [ Routing ] ──▶ [ Razor Page ]
                                                                                      │
Ответ   ◀── [ ExceptionHandler ] ◀── [ HttpsRedirection ] ◀── [ Routing ] ◀─────────┘
```
---

2. Порядок выполнения имеет критическое значение

Middleware настраивается в файле `Program.cs` с помощью методов `app.Use...()`. Они выполняются **строго в том порядке, в котором зарегистрированы** сверху вниз при приходе запроса, и снизу вверх — при возврате ответа.

**Типичный правильный порядок в `Program.cs`:**

1. **Обработка исключений** (`UseExceptionHandler`) — ставится первым, чтобы поймать ошибки всех следующих слоев. Когда мы пройдем вглубь "матрешки", мы развернемся и пойдем наружу в обратном порядке. Обработка исключений окажется внешним слоем (как охранник на выходе из колледжа), и мы точно не пропустим ошибки от более глубоких слоев.
2. **Перенаправление на HTTPS** (`UseHttpsRedirection`) — выполняется сразу, без проверки прав доступа.
3. **Маршрутизация** (`UseRouting`) — определяет, куда именно идет запрос.
4. **CORS** (`UseCors`) — разрешает кросс-доменные запросы (особенно важно для Web API).
5. **Аутентификация и Авторизация** (`UseAuthentication`, `UseAuthorization`) — сначала узнаем _кто_ это, потом проверяем _что ему можно_.
6. **Конечные точки (Endpoints)** (`MapRazorPages`, `MapControllers`) — сам код вашей страницы или API.

Можно написать и добавить в конвейер и свои middleware.

---

3. Методы добавления Middleware в конвейер: `Use`, `Run`, `Map`

- **`app.Use(...)`** — основной метод. Выполняет код и передает управление дальше через `await next()` — проход вглубь матрешки. Код после вызова `await next()` исполнится на выходе из глубины матрешки наружу.
- **`app.Run(...)`** — терминальный (конечный) компонент. Он **не вызывает** следующий компонент и всегда завершает конвейер. Всё, что написано после `Run`, никогда не выполнится. Внутри это просто **`app.Use(...)`** без вызова `await next()`.
- **`app.Map(...)`** — ветвление конвейера. Позволяет создать отдельную ветку обработки для определенного URL-пути (например, `/api` или `/admin`) или условия (`app.MapWhen(...)`).  Если у запроса произошло совпадение с путем или условием, внутри `app.Map(...)` запустится отдельный конвейер, а все `Use(...)`, `Map(...)`, `Run(...)` после него будут проигнорированы.

> **Аналогия:** Можно сравнить сборку конвейера со сборкой игрушечной железной дороги. `Use` добавляет прямой кусок дороги, `Map` — развилку, `Run` с параметрами — тупик. Затем запрос как поезд поедет по этой дороге, попадет в развилки по условиям, доедет до конца, а потом развернется и поедет обратно тем же путем. 

После сборки конвейера нужно обязательно вызвать `app.Run()` без параметров — он запустит конвейер.

> [!CAUTION]
> Не путайте **`app.Run(...)`** с параметрами и **`app.Run()`** без параметров. Первый добавляет "тупиковый" middleware в конвейер, а второй запускает конвейер. К сожалению, тут не очень удачно выбраны названия.

Рассмотрим подробнее на примерах в практической части.

### Реализация на практике

#### 1.1 Разбор конвейера в Program.cs

Шаг 0. Что у нас было изначально (Разбор шаблона)

В исходном `Program.cs` после `var app = builder.Build();` настроен стандартный конвейер для Razor Pages:

- Обработка ошибок и HSTS (только для Production).
- Редирект на HTTPS (`UseHttpsRedirection`).
- Маршрутизация (`UseRouting`).
- Авторизация (`UseAuthorization`).
- Раздача оптимизированной статики (`MapStaticAssets` — новинка .NET 9+).
- Привязка самих страниц Razor (`MapRazorPages`).

---

Шаг 1. «Сносим всё» — убираем всё после `var app = builder.Build();`
```csharp
var builder = WebApplication.CreateBuilder(args);
// ... регистрация сервисов (БД, RazorPages и т.д.) ...

var app = builder.Build();
// Пусто! Даже app.Run() убрали.
```

- **Что произойдет при запуске?**  
    Программа запустится, дойдет до конца метода `Main`, **успешно завершится с кодом 0 и сразу закроется**. Веб-сервер Kestrel даже не начнет слушать порты.
- **Вывод:** `builder.Build()` только _собирает_ приложение в памяти, но не запускает цикл ожидания HTTP-запросов.

---

Шаг 2. Возвращаем `app.Run()` — пустой конвейер
```csharp
var app = builder.Build();

app.Run();
```
- **Что произойдет при запуске?**  
    Kestrel запустится и начнет слушать порты (например, `http://localhost:5000`).
- **Что увидит пользователь в браузере?**  
    При переходе на любой адрес (даже `/Index`) браузер вернет пустую страницу со статусом **`404 Not Found`**.
- **Вывод:** Сервер работает и принимает запросы, но в конвейере нет ни одного Middleware, который бы знал, как на них ответить. Запрос доходит до конца пустой трубы и получает стандартный `404`.

---

Шаг 3. Добавляем терминальную заглушку («Hello World»)

Теперь встроим простейший компонент, который перехватит любой запрос и вернет текст (используем `app.Run` с делегатом — классический пример из документации Microsoft, либо `app.Use` без вызова `next()`).
```csharp
var app = builder.Build();

// Терминальный Middleware-заглушка
app.Run(async context =>
{
    await context.Response.WriteAsync("Hello from Middleware!");
});

app.Run();
```

_(Примечание: если использовать `app.Use(async (context, next) => { await context.Response.WriteAsync("..."); })` без `await next()`, эффект будет тем же — конвейер прервется)._

- **Что изменится?**  
    На **любой** URL (`/`, `/students`, `/abracadabra`) сервер теперь отвечает текстом `Hello from Middleware!` со статусом `200 OK`.
- **Вывод:** Мы перехватили запрос. Но если оставить эту заглушку первой, всё, что мы напишем ниже неё, никогда не сработает (произойдет _short-circuiting_). Поэтому дальше мы её убираем (или превращаем в логгер с вызовом `await next()`).

---

Шаг 4. Возвращаем самое нужное — страницы приложения (`MapRazorPages`)

Убираем заглушку и возвращаем только маппинг страниц. Обратите внимание: мы даже **не добавляем** `UseRouting()`, чтобы показать студентам особенность современных версий .NET.
```csharp
var app = builder.Build();

app.MapRazorPages();

app.Run();
```

- **Что изменится?**  
    Страницы (например, `/` или `/Students`) **оживут** и начнут отдавать HTML!
- **Но что сломалось?**  
    Если открыть страницу в браузере, она будет выглядеть как «привет из 90-х» — **без стилей (CSS), без скриптов (JS) и без картинок**. В консоли браузера (F12) будут ошибки `404` на файлы `bootstrap.min.css` и `site.css`.
- **Вывод:**
    1. `WebApplication` в современном .NET сам неявно добавил `UseRouting()`, поэтому маршруты страниц заработали.
    2. Но конвейер всё еще ничего не знает о файлах на диске (`wwwroot`). Запросы за `.css` не находят подходящей Razor-страницы и падают в `404`.

---

Шаг 5. Возвращаем внешний вид — статические файлы (`MapStaticAssets`)

Добавляем обработку статики (в .NET 9/10/11 это `MapStaticAssets()` + `.WithStaticAssets()`, в более ранних версиях — `app.UseStaticFiles()`).
```csharp
var app = builder.Build();

app.MapStaticAssets();
app.MapRazorPages()
    .WithStaticAssets();

app.Run();
```

- **Что изменится?**  
    При обновлении страницы в браузере **появятся стили Bootstrap, шрифты и картинки**. Сайт выглядит полноценно.
- **Вывод:** Теперь конвейер умеет отдавать и динамические страницы, и статические ресурсы. На этом этапе приложение уже функционально работает для локальной разработки!

>[!INFO]
> - `MapStaticAssets()` — учит сервер отдавать файлы по запросу браузера.
> - `.WithStaticAssets()` — позволяет самим страницам Razor знать о хэшах и сжатых версиях этих файлов, чтобы умнее кэшировать их и подставлять оптимизированные ссылки в HTML. Без него всё работает, просто без продвинутой оптимизации кэширования.

---

Шаг 6. Возвращаем безопасность доступа (`UseAuthorization`)
```csharp
var app = builder.Build();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
    .WithStaticAssets();

app.Run();
```

- **Что изменится визуально?**  
    В текущем проекте (если нет атрибутов `[Authorize]`) визуально не изменится ничего.
- **Зачем это нужно?**  
    Этот компонент проверяет права доступа _перед_ тем, как пустить запрос в `MapRazorPages()`. Важно обратить внимание студентов, что `UseAuthorization()` стоит **после** статики (чтобы стили страницы входа грузились без авторизации) и **до** `MapRazorPages()`.

---

Шаг 7. Возвращаем шифрование трафика (`UseHttpsRedirection`)

```csharp
var app = builder.Build();

app.UseHttpsRedirection();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
    .WithStaticAssets();

app.Run();
```

- **Что изменится?**  
    Если теперь зайти по незащищенному адресу `http://localhost:5000`, сервер вернет код `307 Temporary Redirect` и автоматически перенаправит браузер на `https://localhost:5001`.
- **Зачем это нужно?**  
    Защита данных при передаче по сети. В локальной разработке без этого можно жить, но в реальном вебе HTTP-трафик должен переводиться на HTTPS.

---

Шаг 8. Явная маршрутизация (`UseRouting`)

```csharp
var app = builder.Build();

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
    .WithStaticAssets();

app.Run();
```

- **Что изменится?**  
    В данном конкретном коде — ничего, так как `WebApplication` и так добавлял её автоматически.
- **Зачем её оставляют в шаблоне?**  
    Для явного контроля порядка! Если мы захотим добавить свой кастомный Middleware (например, логирование выбранного маршрута), который должен работать **после** определения маршрута, но **до** проверки авторизации, нам понадобится явная точка `app.UseRouting()`, чтобы вставить свой код между ними.

---

Шаг 9. Самое «ненужное» при разработке — защита для Production (`UseExceptionHandler` и `UseHsts`)

Возвращаем финальный блок в самый верх:
```csharp
var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
    .WithStaticAssets();

app.Run();
```

- **Что изменится прямо сейчас (в режиме Development)?**  
    **Ничего!** Условие `!app.Environment.IsDevelopment()` вернет `false`.
- **Почему это в самом конце нашего списка, но в самом начале `Program.cs`?**
    - При разработке нам не нужен `/Error` — нам нужна стандартная страница разработчика с полным StackTrace ошибки (которую `WebApplication` подключает сам в режиме `Development`). А вот в Production показывать пользователю код и ошибки БД опасно — там сработает `UseExceptionHandler("/Error")`.
    - `UseHsts()` заставляет браузер жестко запоминать, что сайт работает только по HTTPS, и запрещает заходить по HTTP. В разработке это только мешает из-за агрессивного кэширования в браузере, поэтому в `Development` он отключен.
    - И стоят они **в самом верху**, чтобы `UseExceptionHandler` мог поймать исключения, которые вылетят в любом из нижестоящих компонентов.

#### 1.2. Создание собственного Middleware

Напишем свой Middleware, который замеряет время обработки каждого HTTP-запроса и записывает в лог путь запроса, статус ответа и затраченное время в миллисекундах. Это наглядно покажет работу конвейера в обе стороны: код **до** `await next()` выполняется на входе, а код **после** `await next()` — на обратном пути.

---

Способ 1. Без выноса в отдельный класс (Inline в `Program.cs`)

Подходит для быстрых проверок или небольшой логики. Внутри `Program.cs` мы можем сразу использовать встроенный логгер приложения — `app.Logger`.

Куда вставлять?

Размещаем наш компонент сразу после `app.UseHttpsRedirection()`, чтобы замерять время работы всего остального конвейера (маршрутизации, авторизации и работы с базой данных).
```csharp
using System.Diagnostics;

// ... код настройки сервисов ...

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Наш кастомный Middleware для замера времени
app.Use(async (context, next) =>
{
    // 1. Срабатывает на ВХОДЕ (до передачи запроса дальше)
    var stopwatch = Stopwatch.StartNew();
    app.Logger.LogInformation("--> Входящий запрос: {Method} {Path}", 
        context.Request.Method, 
        context.Request.Path);

    // 2. Передаем управление следующему компоненту и ЖДЕМ, пока он отработает
    await next();

    // 3. Срабатывает на ВЫХОДЕ (когда страница или API уже сформировали ответ)
    stopwatch.Stop();
    app.Logger.LogInformation("<-- Ответ готов: статус {StatusCode} за {Elapsed} мс", 
        context.Response.StatusCode, 
        stopwatch.ElapsedMilliseconds);
});

app.UseRouting();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
    .WithStaticAssets();

app.Run();
```

**Что увидим в консоли при открытии страницы `/Students`:**
```
info: StudentRazorPages
      --> Входящий запрос: GET /Students
info: StudentRazorPages
      <-- Ответ готов: статус 200 за 14 мс
```

---

Способ 2. С выносом в отдельный класс (Production-подход)

Когда логики становится больше или Middleware требуется несколько зависимостей через Dependency Injection (DI), его выносят в отдельный класс.

Шаг 1. Создаем класс Middleware

Создаем папку `Middleware` в корне проекта и добавляем в нее файл `RequestTimingMiddleware.cs`.

**Обязательные требования к классу:**

1. Конструктор должен принимать `RequestDelegate next` (ссылку на следующий компонент конвейера) и любые нужные сервисы из DI (в нашем случае `ILogger`).
2. В классе должен быть публичный метод `InvokeAsync(HttpContext context)`.

```csharp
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
```

Шаг 2. Создаем метод расширения (Extension Method)

Чтобы подключение в `Program.cs` выглядело так же лаконично, как у встроенных компонентов (`UseRouting()`, `UseAuthorization()`), создаем в той же папке файл `RequestTimingMiddlewareExtensions.cs`:
```csharp
namespace StudentRazorPages.Middleware;

public static class RequestTimingMiddlewareExtensions
{
    public static IApplicationBuilder UseRequestTiming(this IApplicationBuilder app)
    {
        return app.UseMiddleware<RequestTimingMiddleware>();
    }
}
```

Шаг 3. Подключаем в `Program.cs`

Заменяем громоздкий блок `app.Use(...)` на одну строку:
```csharp
using StudentRazorPages.Middleware;

// ...

app.UseHttpsRedirection();

app.UseRequestTiming(); // Подключаем наш класс Middleware

app.UseRouting();
app.UseAuthorization();
```

#### 1.3. Разница между `app.Use`, `app.Map` и `app.Run`

Чтобы закрепить три главных метода построения конвейера, соберем небольшой тестовый пайплайн прямо в `Program.cs` (вместо стандартных страниц).

Шаг 1. Только терминальный `app.Run`

Начинаем с самого минимального рабочего конвейера, в котором есть только конечная остановка.
```csharp
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.Run(async context =>
{
    Console.WriteLine("[Run] Конечный обработчик");
    await context.Response.WriteAsync("Hello from Run!");
});

app.Run();
```

- **Что происходит при запросе на любой адрес (например, `/`):**
    - **В браузере:** `Hello from Run!`
    - **В консоли:**
        ```
        [Run] Конечный обработчик
        ```
    
- **Вывод:**  
    У `app.Run` в параметрах есть только `context`, но **нет `next`**. Он физически не умеет передавать запрос дальше — это тупик, который формирует ответ и разворачивает его обратно клиенту. _(Ради эксперимента можно вставить еще один `app.Use` или `app.Run` ниже и убедиться, что он никогда не выполнится)._

---

Шаг 2. Добавляем перед `Run` первый `app.Use` (Middleware 1)

Теперь оборачиваем наш `Run` в первый проходной компонент `app.Use`.
```csharp
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Добавляем Middleware 1
app.Use(async (context, next) =>
{
    Console.WriteLine("--> Middleware 1: Вход");
    await next(); // Передаем управление дальше (в Run)
    Console.WriteLine("<-- Middleware 1: Выход");
});

app.Run(async context =>
{
    Console.WriteLine("    [Run] Конечный обработчик");
    await context.Response.WriteAsync("Hello from Run!");
});

app.Run();
```

- **Что происходит при запросе на `/`:**
    - **В браузере:** по-прежнему `Hello from Run!`
    - **В консоли:**
        ```
        --> Middleware 1: Вход
            [Run] Конечный обработчик
        <-- Middleware 1: Выход
        ```

- **Вывод:**  
    Запрос зашел в `Middleware 1`, дошел до строчки `await next()` и «поставил себя на паузу», передав эстафету в `Run`. Когда `Run` закончил работу и сформировал ответ, управление вернулось обратно в `Middleware 1` на строчку после `await next()`.

---

Шаг 3. Добавляем второй `app.Use` (Middleware 2)

Встраиваем еще один проходной компонент между `Middleware 1` и `Run`.
```csharp
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Middleware 1
app.Use(async (context, next) =>
{
    Console.WriteLine("--> Middleware 1: Вход");
    await next();
    Console.WriteLine("<-- Middleware 1: Выход");
});

// Middleware 2
app.Use(async (context, next) =>
{
    Console.WriteLine("   --> Middleware 2: Вход");
    await next();
    Console.WriteLine("   <-- Middleware 2: Выход");
});

app.Run(async context =>
{
    Console.WriteLine("      [Run] Конечный обработчик");
    await context.Response.WriteAsync("Hello from Run!");
});

app.Run();
```
- **Что происходит при запросе на `/`:**
    - **В браузере:** `Hello from Run!`
    - **В консоли (эффект «матрёшки»):**
        ```
        --> Middleware 1: Вход
           --> Middleware 2: Вход
              [Run] Конечный обработчик
           <-- Middleware 2: Выход
        <-- Middleware 1: Выход
        ```
        
- **Вывод:**  
    Наглядно виден принцип стека (LIFO — «последним вошел, первым вышел»): кто зашел в конвейер позже всех (`Middleware 2`), тот выходит из него первым. А `Middleware 1` оборачивает весь процесс снаружи.

---

Шаг 4. Добавляем `app.Map` после второго `Use`

Теперь делаем развилку для адреса `/admin` **после** двух `Use`, но **до** основного `Run`.
```csharp
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Middleware 1
app.Use(async (context, next) =>
{
    Console.WriteLine("--> Middleware 1: Вход");
    await next();
    Console.WriteLine("<-- Middleware 1: Выход");
});

// Middleware 2
app.Use(async (context, next) =>
{
    Console.WriteLine("   --> Middleware 2: Вход");
    await next();
    Console.WriteLine("   <-- Middleware 2: Выход");
});

// Ветвление конвейера для пути /admin
app.Map("/admin", adminApp =>
{
    adminApp.Run(async context =>
    {
        Console.WriteLine("      [Map /admin -> Run] Админ-панель");
        await context.Response.WriteAsync("Hello, Admin!");
    });
});

// Основной конечный обработчик
app.Run(async context =>
{
    Console.WriteLine("      [Run] Обычная страница");
    await context.Response.WriteAsync("Hello from Run!");
});

app.Run();
```

- **Что происходит теперь? Проверяем два разных URL:****1. Заходим на обычный адрес `/` (ветка `Map` не срабатывает):**
    
    - **В браузере:** `Hello from Run!`
    - **В консоли:** запрос пролетает мимо `Map` и идет по старому маршруту в основной `Run`:
        ```
        --> Middleware 1: Вход
           --> Middleware 2: Вход
              [Run] Обычная страница
           <-- Middleware 2: Выход
        <-- Middleware 1: Выход
        ```

    **2. Заходим на адрес `/admin` (срабатывает развилка `Map`):**
    - **В браузере:** `Hello, Admin!`
    - **В консоли:**  
        ```
        --> Middleware 1: Вход
           --> Middleware 2: Вход
              [Map /admin -> Run] Админ-панель
           <-- Middleware 2: Выход
        <-- Middleware 1: Выход
        ```

- **Вывод:**
    1. Поскольку `Middleware 1` и `Middleware 2` стоят **выше** `app.Map`, они продолжают работать для всех запросов (и для `/`, и для `/admin`).
    2. На развилке `app.Map("/admin")` запрос сворачивает в отдельную ветку, завершается тамошним `Run`, **не доходит** до нижнего основного `Run`, а затем так же красиво возвращается обратно через `Middleware 2` и `Middleware 1`.

## 2. Page Filters в Razor Pages (Когда Middleware — это слишком широко)

### Теория

В чем разница между middleware и фильтрами?

Если **Middleware** — это «проходная на входе в завод» (через него проходят **вообще все** HTTP-запросы, включая статику, 404-ошибки и API), то **Фильтры (Filters)** — это «внутренний контроль в конкретном цехе».

**Особенности Page Filters (`IPageFilter` / `IAsyncPageFilter`):**

1. **Знают контекст Razor Pages:** в отличие от Middleware, который видит только сырой `HttpContext`, фильтр знает, какая именно страница (`PageModel`) и какой метод-обработчик (`OnGet`, `OnPost`) сейчас запускаются, а также какие аргументы привязались к модели.
2. **Точечное применение:** фильтр можно повесить на **одну конкретную страницу**, на **целую папку** (например, `/Admin`) или глобально на все страницы (но при этом он всё равно не будет срабатывать на CSS/JS-файлы).
3. **Место в конвейере:** фильтры запускаются уже **внутри** конечной точки `MapRazorPages()` — после того, как отработали маршрутизация, CORS и авторизация.

```
Запрос ──► [ Middleware ] ──► [ Routing ] ──► [ MapRazorPages ]
                                                     │
                                                     ▼
                                            [ Page Filter (До) ]
                                                     │
                                                     ▼
                                            [ OnGet() / OnPost() ]
                                                     │
                                                     ▼
                                            [ Page Filter (После) ]
```

## Практика: Замеряем время работы конкретной страницы

Решим ту же задачу (замер времени выполнения), но теперь только для страницы студентов (`/Students`), не затрагивая остальные страницы и статику.

Шаг 1. Создаем класс фильтра

Создаем папку `Filters` и добавляем файл `PageTimingFilter.cs`. Реализуем интерфейс `IAsyncPageFilter` (асинхронная версия — стандарт в современном ASP.NET Core).

```csharp
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;

namespace StudentRazorPages.Filters;

// Наследуемся от Attribute, чтобы фильтр можно было вешать как [PageTiming] на класс страницы
public class PageTimingFilter : Attribute, IAsyncPageFilter
{
    // 1. Срабатывает ПОСЛЕ выбора метода (OnGet/OnPost), но ДО его выполнения
    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context)
    {
        return Task.CompletedTask;
    }

    // 2. Оборачивает сам вызов OnGet / OnPost (аналог InvokeAsync с next() в Middleware)
    public async Task OnPageHandlerExecutionAsync(
        PageHandlerExecutingContext context, 
        PageHandlerExecutionDelegate next)
    {
        var pageName = context.ActionDescriptor.DisplayName;
        var handlerName = context.HandlerMethod?.Name ?? "Unknown";

        // ДО выполнения обработчика страницы
        var stopwatch = Stopwatch.StartNew();
        Console.WriteLine($"--> [Filter] Старт страницы {pageName} (метод {handlerName})");

        // Передаем управление самой странице (выполняется OnGetAsync / OnPostAsync)
        await next();

        // ПОСЛЕ выполнения обработчика страницы
        stopwatch.Stop();
        Console.WriteLine($"<-- [Filter] Страница {pageName} отработала за {stopwatch.ElapsedMilliseconds} мс");
    }
}
```
---

Шаг 2. Применяем фильтр (3 способа на выбор)

Вариант А: Точечно на одну страницу (через атрибут)

Открываем `Pages/Students/Index.cshtml.cs` и вешаем атрибут прямо на класс модели страницы:
```csharp
using Microsoft.AspNetCore.Mvc.RazorPages;
using StudentRazorPages.Filters;

namespace StudentRazorPages.Pages.Students;

[PageTimingFilter] // Сработает ТОЛЬКО для этой страницы!
public class IndexModel : PageModel
{
    public async Task OnGetAsync()
    {
        // Загрузка студентов из БД...
    }
}
```

_Теперь при открытии главной страницы `/` в консоли будет тишина, а при переходе на `/Students` появятся логи фильтра._

Вариант Б: На целую папку страниц (в `Program.cs`)

Если нужно замерять время для всех страниц в папке `Pages/Students` (и `Index`, и `Create`, и `Edit`), не вешая атрибут на каждый файл:
```csharp
builder.Services.AddRazorPages(options =>
{
    // Применяем фильтр ко всем страницам в папке /Students
    options.Conventions.AddFolderApplicationModelConvention("/Students", model =>
    {
        model.Filters.Add(new PageTimingFilter());
    });
});
```

Вариант В: Глобально на все Razor Pages (но без статики)
```csharp
builder.Services.AddRazorPages(options =>
{
    options.Filters.Add<PageTimingFilter>();
});
```

## 3. Итоговая шпаргалка: Что выбрать?

|Критерий|Middleware|Page Filter|
|---|---|---|
|**На что срабатывает**|На **любой** HTTP-запрос (включая картинки, CSS, 404, API)|Только на страницы Razor Pages|
|**Доступ к данным**|Только сырой `HttpContext` (URL, заголовки, тело)|Знает конкретный `PageModel`, метод (`OnGet`) и параметры|
|**Где настраивается**|В конвейере `Program.cs` (`app.Use...`)|Атрибутом над страницей или в `AddRazorPages(...)`|
|**Типичные задачи**|Глобальная обработка ошибок, HTTPS, CORS, логирование всех запросов|Проверка данных страницы, логирование конкретного `OnPost`, модификация `ViewData`|

## Итог

Что мы сегодня изучили:
- Устройство конвейера запросов (Request Pipeline), принцип «матрёшки» и досрочное прерывание цепочки (Short-circuiting).
- Порядок регистрации встроенных Middleware в Program.cs (UseExceptionHandler, UseHttpsRedirection, MapStaticAssets, UseRouting, UseAuthorization).
- Построение и ветвление конвейера с помощью app.Use, app.Map и терминального app.Run.
- Создание кастомных Middleware (inline через app.Use и в виде отдельных классов с RequestDelegate и InvokeAsync).
- Точечную обработку конкретных страниц Razor Pages с помощью Page Filters (IAsyncPageFilter).
Нужно ли еще что-то скорректировать по стилю или объему?


## ❓ Вопросы для самопроверки
1. В каком порядке выполняются компоненты Middleware при обработке входящего запроса и при возврате исходящего ответа? _(Ответ: сверху вниз при приходе запроса и снизу вверх на обратном пути по принципу «матрёшки» или стека)._
2. Почему `UseExceptionHandler` регистрируют самым первым в конвейере `Program.cs`? _(Ответ: чтобы он «обернул» собой все остальные компоненты и смог перехватить исключения, возникшие на любом последующем этапе)._
3. Зачем нужно прерывание конвейера (Short-circuiting) с точки зрения производительности сервера? _(Ответ: экономия ресурсов CPU и БД при отсеивании невалидных запросов на раннем этапе)._
4. В чем разница между `app.Use` и `app.Run`? _(Ответ: `Use` может передать запрос дальше через `await next()`, а `Run` является терминальным и всегда обрывает цепочку)._
5. Что произойдет с кодом, который зарегистрирован в `Program.cs` после вызова `app.Run(async context => ...)`? _(Ответ: он никогда не выполнится, так как терминальный `Run` завершает конвейер)._
6. Для чего используется метод `app.Map`? _(Ответ: для ветвления конвейера и создания отдельной цепочки обработки для запросов, начинающихся с определенного URL-пути)._
7. Почему в современных шаблонах ASP.NET Core можно не писать `app.UseRouting()` явно, и в каком случае его всё-таки добавляют вручную? _(Ответ: платформа добавляет его автоматически, но явный вызов нужен, если требуется встроить свой Middleware строго после определения маршрута и до проверки авторизации)._
8. Какие два обязательных элемента должен содержать кастомный класс Middleware? _(Ответ: конструктор, принимающий `RequestDelegate next`, и публичный метод `InvokeAsync(HttpContext context)`)._
9. В чем главное отличие Page Filters в Razor Pages от Middleware? _(Ответ: Middleware срабатывает на любой HTTP-запрос, а Page Filter работает точечно на конкретных страницах или папках и имеет доступ к `PageModel` и методам `OnGet`/`OnPost`)._
10. Какими тремя способами можно применить созданный Page Filter в проекте на Razor Pages? _(Ответ: повесить как атрибут на конкретную страницу, применить ко всей папке через `Conventions` или зарегистрировать глобально для всех страниц в `AddRazorPages()`)._

---

➡️ **Перейти к выполнению самостоятельной работы:** [Инструкция к практическому заданию (PRACTICE.md)](./PRACTICE.md)