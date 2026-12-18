using Calculator2.Web.Data;

namespace Calculator2.Web.Services;

public static class RecoveryCodes
{
    public const int ExpirationMinutes = 10;

    private static readonly Random Rnd = new();

    /// <summary>
    /// Создаёт новый 6-значный код для пользователя и инвалидирует предыдущие.
    /// Сущность нужно ещё добавить/сохранить через DbContext (SaveChanges).
    /// </summary>
    public static RecoveryCode CreateFor(User user, AppDbContext db)
    {
        foreach (var old in db.RecoveryCodes.Where(c => c.UserId == user.Id && !c.Used))
        {
            old.Used = true;
        }

        var now = DateTimeOffset.UtcNow;
        var code = new RecoveryCode
        {
            UserId = user.Id,
            Code = Rnd.Next(100000, 1000000).ToString(),
            CreatedUtc = now,
            ExpiresUtc = now.AddMinutes(ExpirationMinutes),
        };
        db.RecoveryCodes.Add(code);
        return code;
    }
}
