using Calculator2.Web.Api;
using Calculator2.Web.Data;
using Calculator2.Web.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// --- База данных (SQLite, файл calculator2.db рядом с приложением) ---
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("Default") ?? "Data Source=calculator2.db"));

// Хеширование паролей (PBKDF2 из ASP.NET Core Identity)
builder.Services.AddSingleton<PasswordHasher<User>>();

// --- Отправка писем ---
builder.Services.Configure<MailOptions>(builder.Configuration.GetSection("Mail"));
var mailOptions = builder.Configuration.GetSection("Mail").Get<MailOptions>() ?? new MailOptions();
if (mailOptions.SmtpEnabled && !string.IsNullOrWhiteSpace(mailOptions.SmtpHost))
{
    builder.Services.AddSingleton<IMailSender, SmtpMailSender>();
}
else
{
    builder.Services.AddSingleton<IMailSender, ConsoleMailSender>();
}

// --- CORS для Angular dev-сервера (http://localhost:4200) ---
builder.Services.AddCors(options => options.AddPolicy(
    "Angular",
    policy => policy
        .WithOrigins("http://localhost:4200")
        .AllowAnyMethod()
        .AllowAnyHeader()));

var app = builder.Build();

// Создаём схему БД при старте (для production лучше использовать миграции EF)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

app.UseCors("Angular");

// Раздача статических файлов (собранный Angular-фронтенд лежит в wwwroot)
app.UseDefaultFiles();
app.UseStaticFiles();

// Статус API
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "Calculator2.Web" }));

// API авторизации
app.MapAuth();

// SPA fallback: все клиентские маршруты (/login, /register, ...) отдаём index.html
app.MapFallbackToFile("index.html");

app.Run();
