using System.Text.RegularExpressions;
using Calculator2.Web.Data;
using Calculator2.Web.Mail;
using Calculator2.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Calculator2.Web.Api;

public static class AuthEndpoints
{
    private static readonly Regex EmailRegex =
        new(@"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$", RegexOptions.Compiled);

    private const int MaxFieldLength = 100;

    public static IEndpointRouteBuilder MapAuth(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("auth");

        group.MapPost("/register", Register);
        group.MapPost("/login", Login);
        group.MapPost("/recovery", RequestRecovery);
        group.MapPost("/recovery/confirm", ConfirmRecovery);

        return app;
    }

    private static async Task<IResult> Register(
        RegisterRequest request,
        AppDbContext db,
        PasswordHasher<User> hasher,
        CancellationToken ct)
    {
        var email = (request.Email ?? "").Trim().ToLowerInvariant();
        var login = (request.Login ?? "").Trim();
        var password = request.Password ?? "";

        if (email.Length > MaxFieldLength || login.Length > MaxFieldLength || password.Length > MaxFieldLength)
        {
            return Results.BadRequest(ApiResults.Error("Слишком длинное поле"));
        }
        if (!EmailRegex.IsMatch(email))
        {
            return Results.BadRequest(ApiResults.Error("Введите корректный E-mail"));
        }
        if (login.Length == 0)
        {
            return Results.BadRequest(ApiResults.Error("Введите логин"));
        }
        if (password.Length < 6)
        {
            return Results.BadRequest(ApiResults.Error("Пароль должен иметь 6 или более символов"));
        }
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            return Results.Conflict(ApiResults.Error("Пользователь с такой почтой уже существует"));
        }
        if (await db.Users.AnyAsync(u => u.Login == login, ct))
        {
            return Results.Conflict(ApiResults.Error("Пользователь с таким логином уже существует"));
        }

        var user = new User
        {
            Email = email,
            Login = login,
            PasswordHash = string.Empty,
            CreatedUtc = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        return Results.Ok(new { message = "Аккаунт успешно создан", user = new { user.Id, user.Email, user.Login } });
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        AppDbContext db,
        PasswordHasher<User> hasher,
        CancellationToken ct)
    {
        var login = (request.Login ?? "").Trim();
        var password = request.Password ?? "";

        if (login.Length == 0 || password.Length == 0)
        {
            return ApiResults.Unauthorized("Неверный логин или пароль");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Login == login, ct);
        if (user is null)
        {
            return ApiResults.Unauthorized("Неверный логин или пароль");
        }

        var verified = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verified == PasswordVerificationResult.Failed)
        {
            return ApiResults.Unauthorized("Неверный логин или пароль");
        }

        return Results.Ok(new { message = "Успешный вход", user = new { user.Id, user.Email, user.Login } });
    }

    private static async Task<IResult> RequestRecovery(
        RecoveryRequest request,
        AppDbContext db,
        IMailSender mail,
        IHostEnvironment env,
        CancellationToken ct)
    {
        var email = (request.Email ?? "").Trim().ToLowerInvariant();
        if (!EmailRegex.IsMatch(email))
        {
            return Results.BadRequest(ApiResults.Error("Введите корректный E-mail"));
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null)
        {
            return Results.NotFound(ApiResults.Error("Пользователь с такой почтой не найден"));
        }

        var code = RecoveryCodes.CreateFor(user, db);
        await db.SaveChangesAsync(ct);
        await mail.SendRecoveryCodeAsync(email, code.Code, ct);

        // В режиме разработки код возвращается в ответе, чтобы не разворачивать SMTP.
        // В Production поля devCode не будет.
        var response = new { message = "Код восстановления отправлен на почту" };
        return env.IsDevelopment()
            ? Results.Ok(new { response.message, devCode = code.Code })
            : Results.Ok(response);
    }

    private static async Task<IResult> ConfirmRecovery(
        RecoveryConfirmRequest request,
        AppDbContext db,
        PasswordHasher<User> hasher,
        CancellationToken ct)
    {
        var email = (request.Email ?? "").Trim().ToLowerInvariant();
        if (!EmailRegex.IsMatch(email))
        {
            return Results.BadRequest(ApiResults.Error("Введите корректный E-mail"));
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null)
        {
            return Results.NotFound(ApiResults.Error("Данный код не существует"));
        }

        // SQLite-провайдер EF не транслирует сравнение DateTimeOffset,
        // поэтому фильтр по сроку действия выполняется на стороне приложения.
        var codeValue = (request.Code ?? "").Trim();
        var now = DateTimeOffset.UtcNow;
        var candidates = await db.RecoveryCodes
            .Where(c => c.UserId == user.Id && c.Code == codeValue && !c.Used)
            .ToListAsync(ct);
        var code = candidates
            .Where(c => c.ExpiresUtc > now)
            .OrderByDescending(c => c.CreatedUtc)
            .FirstOrDefault();
        if (code is null)
        {
            return Results.NotFound(ApiResults.Error("Данный код не существует"));
        }

        code.Used = true;

        var newPassword = request.NewPassword;
        if (!string.IsNullOrWhiteSpace(newPassword))
        {
            if (newPassword.Length < 6)
            {
                return Results.BadRequest(ApiResults.Error("Пароль должен иметь 6 или более символов"));
            }
            user.PasswordHash = hasher.HashPassword(user, newPassword);
        }

        await db.SaveChangesAsync(ct);
        return Results.Ok(new { message = "Код подтверждён" });
    }
}
