using Microsoft.Data.Sqlite;

namespace Calculator2.Web.Services;

/// <summary>
/// Применяет SQL-скрипты создания БД (встроены в сборку как ресурсы)
/// при старте приложения. Скрипты идемпотентны (IF NOT EXISTS),
/// поэтому повторный запуск безопасен.
///
/// Единственный источник схемы — файлы в scripts/database:
///   01_create_database.sql  — инициализация БД (WAL)
///   02_create_tables.sql    — таблицы и индексы (3НФ)
///
/// Версионирование: PRAGMA user_version хранит версию схемы.
/// Если БД существует со старой (неверсионированной) схемой —
/// dev-миграция: наши таблицы удаляются и создаются заново.
/// </summary>
public static class DatabaseInitializer
{
    private const int SchemaVersion = 1;

    private static readonly string[] OurTables =
    {
        "RecoveryCodes",
        "RecoveryRequests",
        "Users",
    };

    public static void Initialize(SqliteConnection connection)
    {
        var currentVersion = Convert.ToInt32(ExecuteScalar(connection, "PRAGMA user_version;"));

        RunScript(connection, "Calculator2.Web.Database.01_create_database.sql");

        if (currentVersion != SchemaVersion)
        {
            // Старая схема (создана до введения версионирования, например
            // прежней версией приложения через EF EnsureCreated):
            // удаляем только наши таблицы и пересоздаём по скриптам.
            foreach (var table in OurTables)
            {
                Execute(connection, $"DROP TABLE IF EXISTS \"{table}\";");
            }
        }

        RunScript(connection, "Calculator2.Web.Database.02_create_tables.sql");
        Execute(connection, $"PRAGMA user_version = {SchemaVersion};");
    }

    private static void RunScript(SqliteConnection connection, string manifestName)
    {
        var assembly = typeof(DatabaseInitializer).Assembly;
        using var stream = assembly.GetManifestResourceStream(manifestName)
            ?? throw new InvalidOperationException($"Встроенный ресурс не найден: {manifestName}");
        using var reader = new StreamReader(stream);
        var sql = reader.ReadToEnd();

        Execute(connection, sql);
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = new SqliteCommand(sql, connection);
        command.ExecuteNonQuery();
    }

    private static object? ExecuteScalar(SqliteConnection connection, string sql)
    {
        using var command = new SqliteCommand(sql, connection);
        return command.ExecuteScalar();
    }
}
