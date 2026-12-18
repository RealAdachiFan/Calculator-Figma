using Calculator2.Web.Api;
using Calculator2.Web.Data;
using Calculator2.Web.Mail;
using Calculator2.Web.Repositories;
using Calculator2.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString =
    builder.Configuration.GetConnectionString("Default") ?? "Data Source=calculator2.db;Foreign Keys=True";

// --- База данных (SQLite, файл calculator2.db рядом с приложением) ---
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));

// --- Сервисы ---
builder.Services.AddSingleton<PasswordHashingService>();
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

// --- Репозитории (все работают с БД) ---
// Users: Entity Framework Core
builder.Services.AddScoped<IUsersRepository, UsersRepository>();
// RecoveryRequests + RecoveryCodes: чистый SQL (ADO.NET)
builder.Services.AddScoped<IRecoveryRepository>(_ => new SqlRecoveryRepository(connectionString));

// --- CORS для Angular dev-сервера (http://localhost:4200) ---
builder.Services.AddCors(options => options.AddPolicy(
    "Angular",
    policy => policy
        .WithOrigins("http://localhost:4200")
        .AllowAnyMethod()
        .AllowAnyHeader()));

var app = builder.Build();

// Создаём/обновляем схему БД SQL-скриптами из scripts/database (идемпотентно).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    using var connection = new SqliteConnection(db.Database.GetDbConnection().ConnectionString);
    connection.Open();
    DatabaseInitializer.Initialize(connection);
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
