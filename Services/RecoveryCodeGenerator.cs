using System.Security.Cryptography;
using System.Text;

namespace Calculator2.Web.Services;

/// <summary>
/// Генерация кодов восстановления: 6 цифр, срок жизни 10 минут.
/// В БД хранится SHA-256-хеш кода, а не сам код.
/// </summary>
public static class RecoveryCodeGenerator
{
    public const int ExpirationMinutes = 10;

    private static readonly Random Rnd = new();

    public static string Generate()
        => Rnd.Next(100000, 1000000).ToString();

    public static string Hash(string code)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    public static long ExpiresInUtc(long issuedUtc)
        => issuedUtc + ExpirationMinutes * 60_000L;
}
