namespace Calculator2.Web.Data;

/// <summary>
/// Пользователь (таблица Users).
/// Временные метки — миллисекунды Unix-эпохи, UTC (INTEGER в SQLite).
/// </summary>
public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string Login { get; set; }

    /// <summary>Хеш пароля (PBKDF2). Пароль в открытом виде не хранится.</summary>
    public required string PasswordHash { get; set; }

    public long CreatedUtc { get; set; }
}
