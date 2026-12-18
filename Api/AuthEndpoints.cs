using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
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

    /// <summary>Политика авторизации для административных эндпоинтов.</summary>
    public const string AdminPolicy = "Admin";

    /// <summary>Единственные роли, которые можно назначить пользователю.</summary>
    private static readonly string[] AssignableRoles = { "user", "admin" };

    public static IEndpointRouteBuilder MapAuth(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("auth");

        // Публичные (явно разрешены без токена — см. middleware default-deny в Program.cs)
        group.MapPost("/register", Register).AllowAnonymous();
        group.MapPost("/login", Login).AllowAnonymous();
        group.MapPost("/recovery", RequestRecovery).AllowAnonymous();
        group.MapPost("/recovery/resend", RequestRecovery).AllowAnonymous();
        group.MapPost("/recovery/confirm", ConfirmRecovery).AllowAnonymous();

        // Авторизуемые: требуют «Authorization: Bearer <JWT>»
        group.MapGet("/me", Me);
        group.MapPost("/password", ChangePassword);

        // Административные: требуют роль admin
        var admin = app.MapGroup("/api/admin").WithTags("admin").RequireAuthorization(AdminPolicy);
        admin.MapGet("/users", ListUsers);
        admin.MapPut("/users/{id:int}/roles", SetUserRoles);

        return app;
    }

    private static async Task<IResult> Register(
        RegisterRequest request,
        IUsersRepository users,
        PasswordHashingService hashing,
        JwtTokenService tokens,
        CancellationToken ct)
    {
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        var login = (request.Login ?? string.Empty).Trim();
        var password = request.Password ?? string.Empty;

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

        var id = await users.CreateAsync(email, login, hashing.Hash(password), new[] { "user" }, ct);
        var created = await users.FindByIdAsync(id, ct);
        var (token, expiresUtc) = tokens.CreateToken(created!.Id, created.Email, created.Login, created.Roles);

        return Results.Ok(new
        {
            message = "Аккаунт успешно создан",
            token,
            tokenType = "Bearer",
            expiresUtc,
            user = new { created.Id, created.Email, created.Login, created.Roles },
        });
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        IUsersRepository users,
        PasswordHashingService hashing,
        JwtTokenService tokens,
        CancellationToken ct)
    {
        var login = (request.Login ?? string.Empty).Trim();
        var password = request.Password ?? string.Empty;

        if (login.Length == 0 || password.Length == 0)
        {
            return ApiResults.Unauthorized("Неверный логин или пароль");
        }

        var user = await users.FindByLoginAsync(login, ct);
        if (user is null || !hashing.Verify(user.PasswordHash, password))
        {
            return ApiResults.Unauthorized("Неверный логин или пароль");
        }

        var (token, expiresUtc) = tokens.CreateToken(user.Id, user.Email, user.Login, user.Roles);
        return Results.Ok(new
        {
            message = "Успешный вход",
            token,
            tokenType = "Bearer",
            expiresUtc,
            user = new { user.Id, user.Email, user.Login, user.Roles },
        });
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
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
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
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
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
            user.Id, RecoveryCodeGenerator.Hash((request.Code ?? string.Empty).Trim()), nowUtc, ct);
        if (!consumed)
        {
            return ApiResults.NotFound("Данный код не существует");
        }

        var newPassword = request.NewPassword;
        if (!string.IsNullOrWhiteSpace(newPassword))
        {
            if (newPassword.Length < 6 || newPassword.Length > MaxFieldLength)
            {
                return newPassword.Length < 6
                    ? ApiResults.BadRequest("Пароль должен иметь 6 или более символов")
                    : ApiResults.BadRequest("Слишком длинное поле");
            }
            await users.SetPasswordHashAsync(user.Id, hashing.Hash(newPassword), ct);
        }

        return Results.Ok(new { message = "Код подтверждён" });
    }

    /// <summary>Профиль текущего пользователя из JWT (GET /api/auth/me).</summary>
    private static async Task<IResult> Me(
        IUsersRepository users,
        ClaimsPrincipal principal,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var id))
        {
            return ApiResults.Unauthorized("Некорректный токен");
        }

        var user = await users.FindByIdAsync(id, ct);
        if (user is null)
        {
            return ApiResults.Unauthorized("Пользователь не найден");
        }

        return Results.Ok(new { user.Id, user.Email, user.Login, user.Roles });
    }

    /// <summary>Смена пароля авторизованным пользователем (POST /api/auth/password).</summary>
    private static async Task<IResult> ChangePassword(
        ChangePasswordRequest request,
        IUsersRepository users,
        PasswordHashingService hashing,
        ClaimsPrincipal principal,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var id))
        {
            return ApiResults.Unauthorized("Некорректный токен");
        }

        var oldPassword = request.OldPassword ?? string.Empty;
        var newPassword = request.NewPassword ?? string.Empty;
        if (newPassword.Length < 6)
        {
            return ApiResults.BadRequest("Пароль должен иметь 6 или более символов");
        }
        if (newPassword.Length > MaxFieldLength)
        {
            return ApiResults.BadRequest("Слишком длинное поле");
        }

        var user = await users.FindByIdAsync(id, ct);
        if (user is null || !hashing.Verify(user.PasswordHash, oldPassword))
        {
            return ApiResults.Unauthorized("Неверный логин или пароль");
        }

        await users.SetPasswordHashAsync(id, hashing.Hash(newPassword), ct);
        return Results.Ok(new { message = "Пароль изменён" });
    }

    /// <summary>Список пользователей (GET /api/admin/users, роль admin).</summary>
    private static async Task<IResult> ListUsers(IUsersRepository users, CancellationToken ct)
    {
        var all = await users.ListAllAsync(ct);
        return Results.Ok(all.Select(u => new { u.Id, u.Email, u.Login, u.Roles }));
    }

    /// <summary>Замена ролей пользователя (PUT /api/admin/users/{id}/roles, роль admin).</summary>
    private static async Task<IResult> SetUserRoles(
        int id,
        SetRolesRequest request,
        IUsersRepository users,
        CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id, ct);
        if (user is null)
        {
            return ApiResults.NotFound("Пользователь не найден");
        }

        var roles = (request.Roles ?? Array.Empty<string>())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();
        if (roles.Count == 0 || roles.Count > 2)
        {
            return ApiResults.BadRequest("Укажите от одной до двух ролей (user, admin)");
        }
        if (roles.Any(r => !AssignableRoles.Contains(r)))
        {
            return ApiResults.BadRequest("Допустимые роли: user, admin");
        }

        await users.SetRolesAsync(id, roles, ct);
        var updated = await users.FindByIdAsync(id, ct);
        return Results.Ok(new
        {
            message = "Роли обновлены",
            user = new { updated!.Id, updated.Email, updated.Login, updated.Roles },
        });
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

    private static bool TryGetUserId(ClaimsPrincipal principal, out int userId)
    {
        var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(sub, out userId);
    }
}
