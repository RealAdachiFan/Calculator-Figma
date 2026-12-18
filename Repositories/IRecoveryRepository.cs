namespace Calculator2.Web.Repositories;

public interface IRecoveryRepository
{
    /// <summary>
    /// Создаёт запрос восстановления и выдаёт ему код (одна транзакция).
    /// Коды принимаются уже в виде SHA-256-хеша.
    /// </summary>
    Task CreateRequestAsync(
        int userId,
        string codeHash,
        long issuedUtc,
        long expiresUtc,
        CancellationToken ct);

    /// <summary>
    /// Помечает неиспользованные действующие коды пользователя использованными
    /// (сценарий повторной отправки: активным остаётся только новый код).
    /// </summary>
    Task InvalidateUnusedCodesAsync(int userId, long nowUtc, CancellationToken ct);

    /// <summary>
    /// Атомарно «сжигает» код: помечает его использованным и помечает
    /// соответствующий запрос подтверждённым (одна транзакция).
    /// Возвращает true, если код найден, действующий и ещё не использован.
    /// </summary>
    Task<bool> ConsumeCodeAsync(int userId, string codeHash, long nowUtc, CancellationToken ct);
}
