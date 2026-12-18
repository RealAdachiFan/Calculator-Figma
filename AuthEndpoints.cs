using System.Text.RegularExpressions;
using Calculator2.Web.Mail;
using Calculator2.Web.Repositories;
using Calculator2.Web.Services;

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
        group.MapPost("/recovery/resend", RequestRecovery);
        group.MapPost("/recovery/confirm", ConfirmRecovery);

        return app;
    }

    private static async Task<IResult> Register(
        RegisterRequest request,
        IUsersRepository users,
        PasswordHashingService hashing,
        CancellationToken ct)
    {
        var email = (request.Email ?? "").Trim().ToLowerInvariant();
        var login = (request.Login ?? "").Trim();
        var password = request.Password ?? "";

        if (email.Length > MaxFieldLength || login.Length > MaxFieldLength || password.Length > MaxFieldLength)
        {
            return ApiResults.BadRequest("Слишком длинное поле");
        }
        if (!EmailRegex.IsMatch(email))
        {
            return ApiResults.BadRequest("Введите корректный E-mail");
        }
        if (login.Length == 0)
        {
            return ApiResults.BadRequest("Введите логин");
        }
        if (password.Length < 6)
        {
            return ApiResults.BadRequest("Пароль должен иметь 6 или более символов");
        }
        if (await users.EmailExistsAsync(email, ct))
        {
            return ApiResults.Conflict("Пользователь с такой почтой уже существует");
        }
        if (await users.LoginExistsAsync(login, ct))
        {
            return ApiResults.Conflict("Пользователь с таким логином уже существует");
        }

        var id = await users.CreateAsync(email, login, hashing.Hash(password), ct);
        return Results.Ok(new { message = "Аккаунт успешно создан", user = new { id, email, login } });
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        IUsersRepository users,
        PasswordHashingService hashing,
        CancellationToken ct)
    {
        var login = (request.Login ?? "").Trim();
        var password = request.Password ?? "";

        if (login.Length == 0 || password.Length == 0)
        {
            return ApiResults.Unauthorized("Неверный логин или пароль");
        }

        var user = await users.FindByLoginAsync(login, ct);
        if (user is null || !hashing.Verify(user.PasswordHash, password))
        {
            return ApiResults.Unauthorized("Неверный логин или пароль");
        }

        return Results.Ok(new { message = "Успешный вход", user = new { user.Id, user.Email, user.Login } });
    }

    /// <summary>Запрос кода восстановления (и повторная отправка — resend).</summary>
    private static async Task<IResult> RequestRecovery(
        RecoveryRequest request,
        IUsersRepository users,
        IRecoveryRepository recovery,
        IMailSender mail,
        IHostEnvironment env,
        CancellationToken ct)
    {
        var email = (request.Email ?? "").Trim().ToLowerInvariant();
        if (!EmailRegex.IsMatch(email))
        {
            return ApiResults.BadRequest("Введите корректный E-mail");
        }

        var user = await users.FindByEmailAsync(email, ct);
        if (user is null)
        {
            return ApiResults.NotFound("Пользователь с такой почтой не найден");
        }

        var code = await SendRecoveryCodeAsync(user.Id, email, recovery, mail, ct);

        // В режиме разработки код дополнительно возвращается в ответе (devCode),
        // чтобы не разворачивать SMTP. В Production поля devCode не будет.
        return env.IsDevelopment()
            ? Results.Ok(new { message = "Код восстановления отправлен на почту", devCode = code })
            : Results.Ok(new { message = "Код восстановления отправлен на почту" });
    }

    private static async Task<IResult> ConfirmRecovery(
        RecoveryConfirmRequest request,
        IUsersRepository users,
        IRecoveryRepository recovery,
        PasswordHashingService hashing,
        CancellationToken ct)
    {
        var email = (request.Email ?? "").Trim().ToLowerInvariant();
        if (!EmailRegex.IsMatch(email))
        {
            return ApiResults.BadRequest("Введите корректный E-mail");
        }

        var user = await users.FindByEmailAsync(email, ct);
        if (user is null)
        {
            return ApiResults.NotFound("Данный код не существует");
        }

        var nowUtc = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var consumed = await recovery.ConsumeCodeAsync(
            user.Id, RecoveryCodeGenerator.Hash((request.Code ?? "").Trim()), nowUtc, ct);
        if (!consumed)
        {
            return ApiResults.NotFound("Данный код не существует");
        }

        var newPassword = request.NewPassword;
        if (!string.IsNullOrWhiteSpace(newPassword))
        {
            if (newPassword.Length < 6)
            {
                return ApiResults.BadRequest("Пароль должен иметь 6 или более символов");
            }
            await users.SetPasswordHashAsync(user.Id, hashing.Hash(newPassword), ct);
        }

        return Results.Ok(new { message = "Код подтверждён" });
    }

    /// <summary>Гасит старые коды пользователя, создаёт запрос с новым кодом и отправляет письмо.</summary>
    private static async Task<string> SendRecoveryCodeAsync(
        int userId,
        string email,
        IRecoveryRepository recovery,
        IMailSender mail,
        CancellationToken ct)
    {
        var nowUtc = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var code = RecoveryCodeGenerator.Generate();

        await recovery.InvalidateUnusedCodesAsync(userId, nowUtc, ct);
        await recovery.CreateRequestAsync(
            userId, RecoveryCodeGenerator.Hash(code), nowUtc, RecoveryCodeGenerator.ExpiresInUtc(nowUtc), ct);
        await mail.SendRecoveryCodeAsync(email, code, ct);

        return code;
    }
}
