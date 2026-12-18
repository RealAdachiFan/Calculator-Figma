# Схема базы данных «Calculator 2»

СУБД: **SQLite 3** (файл `calculator2.db`).
Все временные метки хранятся как `INTEGER` — **миллисекунды Unix-эпохи, UTC**
(единый формат для Entity Framework и чистого SQL, корректная сортировка).

## ER-схема

```mermaid
erDiagram
    USERS {
        INTEGER Id PK "суррогатный ключ"
        TEXT Email UK "уникальный, для входа/восстановления"
        TEXT Login UK "уникальный, для входа"
        TEXT PasswordHash "PBKDF2, пароль в открытом виде не хранится"
        INTEGER CreatedUtc "ms Unix-эпохи, UTC"
    }
    RECOVERY_REQUESTS {
        INTEGER Id PK
        INTEGER UserId FK "Users.Id, ON DELETE CASCADE"
        INTEGER CreatedUtc "момент запроса"
        INTEGER VerifiedUtc "NULL, пока код не подтверждён"
    }
    RECOVERY_CODES {
        INTEGER Id PK
        INTEGER RequestId FK "RecoveryRequests.Id, ON DELETE CASCADE"
        TEXT CodeHash UK "SHA-256 (hex) кода"
        INTEGER IssuedUtc "момент выдачи"
        INTEGER ExpiresUtc "срок действия (10 минут)"
        INTEGER UsedUtc "NULL, пока код не использован"
    }

    USERS ||--o{ RECOVERY_REQUESTS : "создаёт"
    RECOVERY_REQUESTS ||--o{ RECOVERY_CODES : "выдаёт"
```

## Скрипты создания БД

| Скрипт | Назначение |
|---|---|
| [`scripts/database/01_create_database.sql`](../scripts/database/01_create_database.sql) | инициализация БД (в SQLite — файл; включение WAL) |
| [`scripts/database/02_create_tables.sql`](../scripts/database/02_create_tables.sql) | DDL: таблицы и индексы (идемпотентный) |

Приложение применяет оба скрипта **автоматически при старте**
(`Services/DatabaseInitializer.cs`), поэтому схема в БД всегда совпадает
со скриптами в репозитории. Ручной запуск:

```
sqlite3 calculator2.db
> .read 01_create_database.sql
> .read 02_create_tables.sql
> .quit
```

## Проверка нормализации (3НФ)

Определение: отношение в 3НФ, если каждый неключевой атрибут
**не транзитивно** зависит от первичного ключа.

| Таблица | Ключ | Неключевые атрибуты | Зависимости | 3НФ |
|---|---|---|---|---|
| `Users` | `Id` | `Email`, `Login`, `PasswordHash`, `CreatedUtc` | все — прямые атрибуты пользователя; от `Email`/`Login` не зависят никакие другие данные (уникальные индексы) | ✅ |
| `RecoveryRequests` | `Id` | `UserId` (ключевой атрибут — ИК), `CreatedUtc`, `VerifiedUtc` | зависят только от `Id` запроса; данные пользователя (email, логин) **не дублируются** — только `UserId` | ✅ |
| `RecoveryCodes` | `Id` | `RequestId` (ключевой атрибут — ИК), `CodeHash`, `IssuedUtc`, `ExpiresUtc`, `UsedUtc` | зависят только от `Id` кода; данные запроса и пользователя **не дублируются** | ✅ |

Ключевые свойства схемы:

- **Декомпозиция «запрос → код» (1:N)**: один запрос восстановления
  может иметь несколько кодов (сценарий «Переправить код»); старый код
  помечается использованным, новый выдаётся тому же/новому запросу.
  В исходной плоской схеме код и запрос были объединены в одной таблице.
- **Нет транзитивных зависимостей**: ни в одной таблице нет атрибута,
  который зависел бы от неключевого атрибута другой строки
  (email/логин пользователя дублируются только в `Users`).
- **Целостность**: `ON DELETE CASCADE` — удаление пользователя
  каскадно удаляет запросы и коды; уникальные индексы гарантируют
  уникальность `Email`, `Login` и `CodeHash`.
- **Безопасность**: в `RecoveryCodes` хранится **SHA-256-хеш** кода,
  а не сам код; в `Users` — PBKDF2-хеш пароля.

## Кто как работает с таблицами

| Таблицы | Репозиторий | Технология |
|---|---|---|
| `Users` | `Repositories/UsersRepository.cs` | **Entity Framework Core** |
| `RecoveryRequests`, `RecoveryCodes` | `Repositories/SqlRecoveryRepository.cs` | **чистый SQL** (ADO.NET, `Microsoft.Data.Sqlite`, транзакции) |
