namespace Calculator2.Web.Repositories;

/// <summary>Пользователь из репозитория (с хешем пароля — для проверки при входе).</summary>
public sealed record UserRecord(int Id, string Email, string Login, string PasswordHash);
