using Microsoft.Data.Sqlite;

namespace Calculator2.Web.Repositories;

/// <summary>
/// Репозиторий восстановления пароля. Работает через **чистый SQL**
/// (ADO.NET, Microsoft.Data.Sqlite) без Entity Framework:
/// таблицы RecoveryRequests и RecoveryCodes, явные транзакции.
/// </summary>
public class SqlRecoveryRepository(string connectionString) : IRecoveryRepository
{
    private SqliteConnection CreateConnection()
    {
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        return connection;
    }

    public async Task CreateRequestAsync(
        int userId,
        string codeHash,
        long issuedUtc,
        long expiresUtc,
        CancellationToken ct)
    {
        using var connection = CreateConnection();
        await using var tx = (SqliteTransaction)await connection.BeginTransactionAsync(ct);
        try
        {
            using (var insertRequest = new SqliteCommand(
                """
                INSERT INTO "RecoveryRequests" ("UserId", "CreatedUtc", "VerifiedUtc")
                VALUES (@userId, @issuedUtc, NULL);
                """, connection, tx))
            {
                insertRequest.Parameters.AddWithValue("@userId", userId);
                insertRequest.Parameters.AddWithValue("@issuedUtc", issuedUtc);
                await insertRequest.ExecuteNonQueryAsync(ct);
            }

            long requestId;
            using (var selectId = new SqliteCommand("SELECT last_insert_rowid();", connection, tx))
            {
                requestId = (long)(await selectId.ExecuteScalarAsync(ct))!;
            }

            using (var insertCode = new SqliteCommand(
                """
                INSERT INTO "RecoveryCodes" ("RequestId", "CodeHash", "IssuedUtc", "ExpiresUtc", "UsedUtc")
                VALUES (@requestId, @codeHash, @issuedUtc, @expiresUtc, NULL);
                """, connection, tx))
            {
                insertCode.Parameters.AddWithValue("@requestId", requestId);
                insertCode.Parameters.AddWithValue("@codeHash", codeHash);
                insertCode.Parameters.AddWithValue("@issuedUtc", issuedUtc);
                insertCode.Parameters.AddWithValue("@expiresUtc", expiresUtc);
                await insertCode.ExecuteNonQueryAsync(ct);
            }

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task InvalidateUnusedCodesAsync(int userId, long nowUtc, CancellationToken ct)
    {
        using var connection = CreateConnection();
        using var command = new SqliteCommand(
            """
            UPDATE "RecoveryCodes"
            SET "UsedUtc" = @nowUtc
            WHERE "UsedUtc" IS NULL
              AND "ExpiresUtc" > @nowUtc
              AND "RequestId" IN (
                  SELECT "Id" FROM "RecoveryRequests" WHERE "UserId" = @userId
              )
            """, connection);
        command.Parameters.AddWithValue("@nowUtc", nowUtc);
        command.Parameters.AddWithValue("@userId", userId);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> ConsumeCodeAsync(int userId, string codeHash, long nowUtc, CancellationToken ct)
    {
        using var connection = CreateConnection();
        await using var tx = (SqliteTransaction)await connection.BeginTransactionAsync(ct);
        try
        {
            (int codeId, int requestId)? found;
            using (var find = new SqliteCommand(
                """
                SELECT c."Id", c."RequestId"
                FROM "RecoveryCodes" c
                JOIN "RecoveryRequests" r ON r."Id" = c."RequestId"
                WHERE r."UserId" = @userId
                  AND c."CodeHash" = @codeHash
                  AND c."UsedUtc" IS NULL
                  AND c."ExpiresUtc" > @nowUtc
                """, connection, tx))
            {
                find.Parameters.AddWithValue("@userId", userId);
                find.Parameters.AddWithValue("@codeHash", codeHash);
                find.Parameters.AddWithValue("@nowUtc", nowUtc);

                found = null;
                await using var reader = await find.ExecuteReaderAsync(ct);
                if (await reader.ReadAsync(ct))
                {
                    found = (reader.GetInt32(0), reader.GetInt32(1));
                }
            }

            if (found is null)
            {
                await tx.RollbackAsync(ct);
                return false;
            }

            using (var useCode = new SqliteCommand(
                "UPDATE \"RecoveryCodes\" SET \"UsedUtc\" = @nowUtc WHERE \"Id\" = @codeId;",
                connection, tx))
            {
                useCode.Parameters.AddWithValue("@nowUtc", nowUtc);
                useCode.Parameters.AddWithValue("@codeId", found.Value.codeId);
                await useCode.ExecuteNonQueryAsync(ct);
            }

            using (var verifyRequest = new SqliteCommand(
                """
                UPDATE "RecoveryRequests"
                SET "VerifiedUtc" = @nowUtc
                WHERE "Id" = @requestId AND "VerifiedUtc" IS NULL
                """, connection, tx))
            {
                verifyRequest.Parameters.AddWithValue("@nowUtc", nowUtc);
                verifyRequest.Parameters.AddWithValue("@requestId", found.Value.requestId);
                await verifyRequest.ExecuteNonQueryAsync(ct);
            }

            await tx.CommitAsync(ct);
            return true;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}
