namespace Calculator2.Web.Api;

public record RegisterRequest(string? Email, string? Login, string? Password);

public record LoginRequest(string? Login, string? Password);

public record RecoveryRequest(string? Email);

/// <param name="NewPassword">Необязательный новый пароль (если UI позже получит такой шаг).</param>
public record RecoveryConfirmRequest(string? Email, string? Code, string? NewPassword = null);

/// <summary>Смена пароля авторизованным пользователем (POST /api/auth/password).</summary>
public record ChangePasswordRequest(string? OldPassword, string? NewPassword);

/// <summary>Замена ролей пользователя администратором (PUT /api/admin/users/{id}/roles).</summary>
public record SetRolesRequest(string[]? Roles);

public static class ApiResults
{
    public static object Error(string message) => new { message };

    public static IResult BadRequest(string message) => Results.Json(Error(message), statusCode: StatusCodes.Status400BadRequest);

    public static IResult Unauthorized(string message) => Results.Json(Error(message), statusCode: StatusCodes.Status401Unauthorized);

    public static IResult Forbidden(string message) => Results.Json(Error(message), statusCode: StatusCodes.Status403Forbidden);

    public static IResult NotFound(string message) => Results.Json(Error(message), statusCode: StatusCodes.Status404NotFound);

    public static IResult Conflict(string message) => Results.Json(Error(message), statusCode: StatusCodes.Status409Conflict);
}
