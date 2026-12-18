# Pull Request: Бэкенд 3НФ + репозитории (EF Core и SQL)

Ветка: `feature/backend-3nf-repositories` → `main`

## Что сделано

1. **БД приведена к 3НФ**: плоская схема `Users + RecoveryCodes` заменена
   тремя таблицами `Users → RecoveryRequests → RecoveryCodes` (1:N, 1:N).
   Запрос восстановления отделён от кода: один запрос может иметь несколько
   кодов (сценарий «переправить код»), старый код гасится, новый выдаётся.
2. **Заглушки убраны, все данные — в БД**: все 5 эндпоинтов
   (`register`, `login`, `recovery`, `recovery/resend`, `recovery/confirm`)
   читают/пишут SQLite через репозитории. Коды восстановления хранятся
   в БД (SHA-256-хеш), срок жизни 10 минут, одноразовые.
3. **Репозиторий на чистом SQL**: `Repositories/SqlRecoveryRepository.cs`
   (ADO.NET, `Microsoft.Data.Sqlite`) — таблицы `RecoveryRequests` и
   `RecoveryCodes`, явные транзакции (`ConsumeCode` атомарно гасит код
   и помечает запрос подтверждённым).
4. **Репозиторий на Entity Framework**: `Repositories/UsersRepository.cs`
   (EF Core, таблица `Users`). Эндпоинты обращаются только к интерфейсам
   репозиториев — прямого доступа к `DbContext` в API нет.
5. **Скрипты создания БД и таблиц** — `scripts/database/01_create_database.sql`,
   `scripts/database/02_create_tables.sql` (встроены в сборку, применяются
   автоматически при старте, идемпотентны).
6. **Схема БД** — [`docs/database-schema.md`](database-schema.md)
   (ER-диаграмма Mermaid + таблица проверки 3НФ).

## API (после изменений)

| Метод | URL | Тело |
|---|---|---|
| POST | `/api/auth/register` | `{ email, login, password }` |
| POST | `/api/auth/login` | `{ login, password }` |
| POST | `/api/auth/recovery` | `{ email }` |
| POST | `/api/auth/recovery/resend` | `{ email }` (новое) |
| POST | `/api/auth/recovery/confirm` | `{ email, code, newPassword? }` |

Ошибки: `{"message": "…"}` — 400/401/404/409, формулировки совпадают
с текстами фронтенда.

## Скрипты создания БД и таблиц

### `scripts/database/01_create_database.sql`

```sql
-- В SQLite база данных — это файл (calculator2.db): CREATE DATABASE
-- не существует, файл создаётся при первом обращении.
-- Настройка режима журнала WAL (сохраняется в файле БД):
PRAGMA journal_mode = WAL;

-- Контрольная проверка: файл иницициализирован как БД SQLite.
SELECT 1 AS database_is_ready;
```

### `scripts/database/02_create_tables.sql`

```sql
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS "Users" (
    "Id"           INTEGER PRIMARY KEY AUTOINCREMENT,
    "Email"        TEXT    NOT NULL,
    "Login"        TEXT    NOT NULL,
    "PasswordHash" TEXT    NOT NULL,
    "CreatedUtc"   INTEGER NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Email" ON "Users" ("Email");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Login" ON "Users" ("Login");

CREATE TABLE IF NOT EXISTS "RecoveryRequests" (
    "Id"          INTEGER PRIMARY KEY AUTOINCREMENT,
    "UserId"      INTEGER NOT NULL REFERENCES "Users" ("Id") ON DELETE CASCADE,
    "CreatedUtc"  INTEGER NOT NULL,
    "VerifiedUtc" INTEGER
);

CREATE INDEX IF NOT EXISTS "IX_RecoveryRequests_UserId" ON "RecoveryRequests" ("UserId");

CREATE TABLE IF NOT EXISTS "RecoveryCodes" (
    "Id"         INTEGER PRIMARY KEY AUTOINCREMENT,
    "RequestId"  INTEGER NOT NULL REFERENCES "RecoveryRequests" ("Id") ON DELETE CASCADE,
    "CodeHash"   TEXT    NOT NULL,
    "IssuedUtc"  INTEGER NOT NULL,
    "ExpiresUtc" INTEGER NOT NULL,
    "UsedUtc"    INTEGER
);

CREATE INDEX IF NOT EXISTS "IX_RecoveryCodes_RequestId" ON "RecoveryCodes" ("RequestId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_RecoveryCodes_CodeHash" ON "RecoveryCodes" ("CodeHash");
```

## Схема базы данных (ER)

```mermaid
erDiagram
    USERS ||--o{ RECOVERY_REQUESTS : "создаёт"
    RECOVERY_REQUESTS ||--o{ RECOVERY_CODES : "выдаёт"

    USERS {
        INTEGER Id PK
        TEXT Email UK
        TEXT Login UK
        TEXT PasswordHash "PBKDF2"
        INTEGER CreatedUtc "ms Unix-эпохи, UTC"
    }
    RECOVERY_REQUESTS {
        INTEGER Id PK
        INTEGER UserId FK
        INTEGER CreatedUtc
        INTEGER VerifiedUtc "NULL, пока не подтверждён"
    }
    RECOVERY_CODES {
        INTEGER Id PK
        INTEGER RequestId FK
        TEXT CodeHash UK "SHA-256 (hex)"
        INTEGER IssuedUtc
        INTEGER ExpiresUtc
        INTEGER UsedUtc "NULL, пока не использован"
    }
```

### Проверка 3НФ

| Таблица | Ключ | Неключевые атрибуты | 3НФ |
|---|---|---|---|
| `Users` | `Id` | `Email`, `Login`, `PasswordHash`, `CreatedUtc` — прямые атрибуты пользователя, транзитивных зависимостей нет (Email/Login только уникальные индексы) | ✅ |
| `RecoveryRequests` | `Id` | `UserId` (ИК), `CreatedUtc`, `VerifiedUtc` — зависят только от `Id`; данные пользователя не дублируются | ✅ |
| `RecoveryCodes` | `Id` | `RequestId` (ИК), `CodeHash`, `IssuedUtc`, `ExpiresUtc`, `UsedUtc` — зависят только от `Id`; данные запроса/пользователя не дублируются | ✅ |

## Тестирование

Проверен прогон из 18 сценариев против живого API (регистрация; дубли email/лога → 409;
некорректный email / короткий пароль → 400; вход 200/401; восстановление по неизвестной
почте → 404; выдача кода → 200 + `devCode`; resend → 200 + новый код; старый код после
resend → 404; неверный код → 404; верный код + смена пароля → 200; повторное
использование кода → 404; старый пароль после сброса → 401; новый пароль → 200;
CORS preflight → 204; health + SPA index → 200/200). Все пройдены.

## Примечания

- Фронтенд не менялся (подключение к API — отдельный шаг, `TODO` сохранены).
- Старая неверсионированная dev-БД пересоздаётся автоматически при старте
  (`DatabaseInitializer`, проверка `PRAGMA user_version`).
