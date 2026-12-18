using Calculator2.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Calculator2.Web.Repositories;

/// <summary>
/// Репозиторий пользователей. Работает через **Entity Framework Core**.
/// </summary>
public class UsersRepository(AppDbContext db) : IUsersRepository
{
    public Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct)
    {
        var query = db.Users
            .Where(x => x.Email == email)
            .Select(x => new UserRecord(x.Id, x.Email, x.Login, x.PasswordHash))
            .FirstOrDefaultAsync(ct);
        return query;
    }

    public Task<UserRecord?> FindByLoginAsync(string login, CancellationToken ct)
    {
        var query = db.Users
            .Where(x => x.Login == login)
            .Select(x => new UserRecord(x.Id, x.Email, x.Login, x.PasswordHash))
            .FirstOrDefaultAsync(ct);
        return query;
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct)
        => db.Users.AnyAsync(x => x.Email == email, ct);

    public Task<bool> LoginExistsAsync(string login, CancellationToken ct)
        => db.Users.AnyAsync(x => x.Login == login, ct);

    public async Task<int> CreateAsync(string email, string login, string passwordHash, CancellationToken ct)
    {
        var user = new User
        {
            Email = email,
            Login = login,
            PasswordHash = passwordHash,
            CreatedUtc = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return user.Id;
    }

    public async Task SetPasswordHashAsync(int userId, string passwordHash, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null)
        {
            throw new InvalidOperationException($"Пользователь {userId} не найден");
        }
        user.PasswordHash = passwordHash;
        await db.SaveChangesAsync(ct);
    }
}
