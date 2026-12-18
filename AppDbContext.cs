using Microsoft.EntityFrameworkCore;

namespace Calculator2.Web.Data;

/// <summary>
/// Контекст Entity Framework.
///
/// Через EF работают таблицы Users, Roles, UserRoles (репозиторий UsersRepository).
/// Таблицы RecoveryRequests/RecoveryCodes сознательно не описаны:
/// они принадлежат SqlRecoveryRepository (чистый SQL) — так в приложении
/// каждая таблица обслуживается ровно одним репозиторием.
/// Схема БД создаётся скриптами scripts/database (DatabaseInitializer),
/// модель EF должна им соответствовать.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Email).IsRequired();
            entity.Property(x => x.Login).IsRequired();
            entity.Property(x => x.PasswordHash).IsRequired();
            entity.Property(x => x.CreatedUtc).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique().HasDatabaseName("IX_Users_Email");
            entity.HasIndex(x => x.Login).IsUnique().HasDatabaseName("IX_Users_Login");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Name).IsRequired();
            entity.HasIndex(x => x.Name).IsUnique().HasDatabaseName("IX_Roles_Name");
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.ToTable("UserRoles");
            entity.HasKey(x => new { x.UserId, x.RoleId });
            entity.Property(x => x.UserId).IsRequired();
            entity.Property(x => x.RoleId).IsRequired();
            entity.HasIndex(x => x.RoleId).HasDatabaseName("IX_UserRoles_RoleId");
        });
    }
}
