using Calculator2.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Calculator2.Web.Repositories;

/// <summary>
/// Репозиторий пользователей. Работает через **Entity Framework Core**:
/// таблицы Users, Roles, UserRoles.
/// </summary>
public class UsersRepository(AppDbContext db) : IUsersRepository
{
    public async Task<UserRecord?> FindByIdAsync(int id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == id, ct);
        return user is null ? null : await ToRecordAsync(user, ct);
    }

    public async Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.Email == email, ct);
        return user is null ? null : await ToRecordAsync(user, ct);
    }

    public async Task<UserRecord?> FindByLoginAsync(string login, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.Login == login, ct);
        return user is null ? null : await ToRecordAsync(user, ct);
    }

    public async Task<IReadOnlyList<UserRecord>> ListAllAsync(CancellationToken ct)
    {
        var users = await db.Users.OrderBy(x => x.Id).ToListAsync(ct);
        var names = await (
            from ur in db.UserRoles
            join r in db.Roles on ur.RoleId equals r.Id
            select new { ur.UserId, r.Name })
            .ToListAsync(ct);

        var rolesByUser = names
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Name).OrderBy(n => n).ToArray());

        return users
            .Select(u => new UserRecord(
                u.Id, u.Email, u.Login, u.PasswordHash,
                rolesByUser.TryGetValue(u.Id, out var roles) ? roles : Array.Empty<string>()))
            .ToList();
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct)
        => db.Users.AnyAsync(x => x.Email == email, ct);

    public Task<bool> LoginExistsAsync(string login, CancellationToken ct)
        => db.Users.AnyAsync(x => x.Login == login, ct);

    public Task<int> CountAsync(CancellationToken ct)
        => db.Users.CountAsync(ct);

    public async Task<int> CreateAsync(string email, string login, string passwordHash, IEnumerable<string> roles, CancellationToken ct)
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

        await AssignRolesCoreAsync(user.Id, roles, ct);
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

    public async Task SetRolesAsync(int userId, IEnumerable<string> roles, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null)
        {
            throw new InvalidOperationException($"Пользователь {userId} не найден");
        }

        var existing = await db.UserRoles.Where(x => x.UserId == userId).ToListAsync(ct);
        foreach (var entry in existing)
        {
            db.UserRoles.Remove(entry);
        }
        await db.SaveChangesAsync(ct);

        await AssignRolesCoreAsync(userId, roles, ct);
    }

    private async Task<UserRecord> ToRecordAsync(User user, CancellationToken ct)
        => new(user.Id, user.Email, user.Login, user.PasswordHash, await RoleNamesForAsync(user.Id, ct));

    private async Task<IReadOnlyList<string>> RoleNamesForAsync(int userId, CancellationToken ct)
        => await (
            from ur in db.UserRoles
            where ur.UserId == userId
            join r in db.Roles on ur.RoleId equals r.Id
            orderby r.Name
            select r.Name)
            .ToListAsync(ct);

    private async Task AssignRolesCoreAsync(int userId, IEnumerable<string> roles, CancellationToken ct)
    {
        foreach (var name in roles)
        {
            var roleId = await db.Roles
                .Where(r => r.Name == name)
                .Select(r => r.Id)
                .FirstOrDefaultAsync(ct);
            if (roleId > 0)
            {
                db.UserRoles.Add(new UserRole { UserId = userId, RoleId = roleId });
            }
        }
        await db.SaveChangesAsync(ct);
    }
}
