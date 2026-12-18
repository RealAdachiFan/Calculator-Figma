namespace Calculator2.Web.Repositories;

public interface IUsersRepository
{
    Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct);
    Task<UserRecord?> FindByLoginAsync(string login, CancellationToken ct);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct);
    Task<bool> LoginExistsAsync(string login, CancellationToken ct);
    Task<int> CreateAsync(string email, string login, string passwordHash, CancellationToken ct);
    Task SetPasswordHashAsync(int userId, string passwordHash, CancellationToken ct);
}
