using System.Text;
using Calculator2.Web.Api;
using Calculator2.Web.Data;
using Calculator2.Web.Mail;
using Calculator2.Web.Repositories;
using Calculator2.Web.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var connectionString =
    builder.Configuration.GetConnectionString("Default") ?? "Data Source=calculator2.db;Foreign Keys=True";

// --- База данных (SQLite, файл calculator2.db рядом с приложением) ---
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));

// --- Сервисы ---
builder.Services.AddSingleton<PasswordHashingService>();

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.Secret))
{
    throw new InvalidOperationException("Не задан Auth:Jwt:Secret (appsettings.json)");
}
if (jwtOptions.Secret.Length < 32)
{
    throw new InvalidOperationException("Auth:Jwt:Secret слишком короткий (минимум 32 символа)");
}
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddSingleton<JwtTokenService>();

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
// Users + Roles + UserRoles: Entity Framework Core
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

// --- JWT-авторизация: токен «Authorization: Bearer <token>» в каждом авторизуемом запросе ---
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Клеймы в «сыром» виде (sub, email, login, role),
        // без маппинга в URI ClaimTypes.*
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret)),
            ValidateLifetime = true,
            RoleClaimType = "role",
            NameClaimType = "login",
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AuthEndpoints.AdminPolicy, policy => policy.RequireRole("admin"));
});

var app = builder.Build();

// Создаём/обновляем схему БД SQL-скриптами из scripts/database (идемпотентно).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    using var connection = new SqliteConnection(db.Database.GetDbConnection().ConnectionString);
    connection.Open();
    DatabaseInitializer.Initialize(connection);
}

// Демо-администратор — только если БД пустая (первый запуск).
// Для разработки; в Production удалите этот блок.
const string demoAdminEmail = "admin@calculator2.local";
const string demoAdminLogin = "admin";
const string demoAdminPassword = "admin123";
using (var scope = app.Services.CreateScope())
{
    var users = scope.ServiceProvider.GetRequiredService<IUsersRepository>();
    if (await users.CountAsync(CancellationToken.None) == 0)
    {
        var hashing = scope.ServiceProvider.GetRequiredService<PasswordHashingService>();
        await users.CreateAsync(demoAdminEmail, demoAdminLogin, hashing.Hash(demoAdminPassword), new[] { "admin" }, CancellationToken.None);
        app.Logger.LogInformation("Создан демо-администратор: {Login} / {Password}", demoAdminLogin, demoAdminPassword);
    }
}

app.UseCors("Angular");

// JWT: чтение и валидация заголовка Authorization
app.UseAuthentication();
app.UseAuthorization();

// Default-deny: все /api/* требуют валидный токен, кроме явно публичных.
// (Статика и SPA — не под /api — не затрагиваются.)
var publicApiPaths = new[]
{
    "/api/health",
    "/api/auth/login",
    "/api/auth/register",
    "/api/auth/recovery", // покрывает и /recovery/resend, и /recovery/confirm
};
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    var isPublicApi = publicApiPaths.Any(p => path == p || path.StartsWith(p + '/', StringComparison.Ordinal));
    if (path.StartsWith("/api/", StringComparison.Ordinal) && !isPublicApi && context.User.Identity is not { IsAuthenticated: true })
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { message = "Требуется авторизация" });
        return;
    }
    await next();
});

// Раздача статических файлов (собранный Angular-фронтенд лежит в wwwroot)
app.UseDefaultFiles();
app.UseStaticFiles();

// Статус API (публичный)
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "Calculator2.Web" }));

// API авторизации (public + user + admin — внутри MapAuth)
app.MapAuth();

// SPA fallback: все клиентские маршруты (/login, /register, ...) отдаём index.html
app.MapFallbackToFile("index.html");

app.Run();
