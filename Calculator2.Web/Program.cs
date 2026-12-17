var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// Раздача статических файлов (собранный Angular-фронтенд лежит в wwwroot)
app.UseDefaultFiles();
app.UseStaticFiles();

// Плейсхолдер API — сюда позже подключим реальную бэкенд-логику
// (авторизация, регистрация, восстановление пароля и т.д.)
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "Calculator2.Web" }));

// SPA fallback: все клиентские маршруты (/login, /register, ...) отдаём index.html
app.MapFallbackToFile("index.html");

app.Run();
