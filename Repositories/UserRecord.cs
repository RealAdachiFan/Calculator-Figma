namespace Calculator2.Web.Repositories;

/// <summary>
/// Пользователь из репозитория (с хешем пароля и списком ролей —
/// хеш нужен для проверки при входе, роли — для выдачи JWT-токена).
/// </summary>
public sealed record UserRecord(
    int Id,
    string Email,
    string Login,
    string PasswordHash,
    IReadOnlyList<string> Roles);
