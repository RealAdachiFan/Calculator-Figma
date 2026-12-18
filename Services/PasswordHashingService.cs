using Microsoft.AspNetCore.Identity;

namespace Calculator2.Web.Services;

/// <summary>
/// Хеширование паролей (PBKDF2 из ASP.NET Core Identity).
/// Отдельная обвязка, чтобы API не зависел от типа сущности EF.
/// </summary>
public sealed class PasswordHashingService
{
    private static readonly PasswordHasher<object> Hasher = new();

    public string Hash(string password)
        => Hasher.HashPassword(null!, password);

    public bool Verify(string storedHash, string password)
        => Hasher.VerifyHashedPassword(null!, storedHash, password) != PasswordVerificationResult.Failed;
}
