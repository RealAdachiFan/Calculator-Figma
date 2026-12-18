namespace Calculator2.Web.Repositories;

public interface IUsersRepository
{
    Task<UserRecord?> FindByIdAsync(int id, CancellationToken ct);
    Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct);
    Task<UserRecord?> FindByLoginAsync(string login, CancellationToken ct);

    /// <summary>Все пользователи (для административных эндпоинтов).</summary>
    Task<IReadOnlyList<UserRecord>> ListAllAsync(CancellationToken ct);

    Task<bool> EmailExistsAsync(string email, CancellationToken ct);
    Task<bool> LoginExistsAsync(string login, CancellationToken ct);
    Task<int> CountAsync(CancellationToken ct);

    /// <summary>
    /// Создаёт пользователя и назначает роли
    /// (имена ролей из таблицы Roles; неизвестные имена игнорируются).
    /// </summary>
    Task<int> CreateAsync(string email, string login, string passwordHash, IEnumerable<string> roles, CancellationToken ct);

    Task SetPasswordHashAsync(int userId, string passwordHash, CancellationToken ct);

    /// <summary>Заменяет набор ролей пользователя указанным списком.</summary>
    Task SetRolesAsync(int userId, IEnumerable<string> roles, CancellationToken ct);
}
