# Pull Request: Бэкенд 3НФ, репозитории (EF + SQL) и система авторизации (роли + JWT)

Ветка: `feature/auth-roles-jwt` → `main` (содержит два коммита: 3НФ/репозитории
и система авторизации; можно разбить на два PR).

## Что сделано

### 1. БД приведена к 3НФ

Плоская схема `Users + RecoveryCodes` заменена пятью таблицами
`Users → RecoveryRequests → RecoveryCodes` (1:N, 1:N) + `Roles`, `UserRoles`
(M:N). Запрос восстановления отделён от кода: один запрос может иметь несколько
кодов (сценарий «переправить код»), старый код гасится, новый выдаётся.

### 2. Заглушки убраны, все данные — в БД

Все эндпоинты читают/пишут SQLite через репозитории. Коды восстановления
хранятся в БД (SHA-256-хеш), срок жизни 10 минут, одноразовые.

### 3. Репозиторий на чистом SQL

`Repositories/SqlRecoveryRepository.cs` (ADO.NET, `Microsoft.Data.Sqlite`) —
таблицы `RecoveryRequests` и `RecoveryCodes`, явные транзакции
(`ConsumeCode` атомарно гасит код и помечает запрос подтверждённым).

### 4. Репозиторий на Entity Framework

`Repositories/UsersRepository.cs` (EF Core) — таблицы `Users`, `Roles`,
`UserRoles`. Эндпоинты обращаются только к интерфейсам репозиториев —
прямого доступа к `DbContext` в API нет.

### 5. Скрипты создания БД и таблиц

`scripts/database/01_create_database.sql`, `scripts/database/02_create_tables.sql`
(встроены в сборку, применяются при старте, идемпотентны, версия схемы —
`PRAGMA user_version`, сейчас v2).

### 6. Система авторизации (роли + JWT)

- **Роли**: `public` (аноним), `user` (новый пользователь), `admin` —
  таблицы `Roles` + `UserRoles` (M:N, составной ключ).
- **Токен**: `login`/`register` возвращают **JWT** (HS256; клеймы `sub`,
  `email`, `login`, `role`; срок — `Auth:Jwt:ExpireMinutes`, 60 минут).
  В каждом авторизуемом запросе — `Authorization: Bearer <token>`;
  пароль повторно не передаётся (и хеш клиента тоже — хеш становится
  самим паролем; PBKDF2 — только на сервере, в пути — HTTPS).
- **Защита — default-deny**: все `/api/*` требуют валидный токен
  (401 без токена, 403 без нужной роли); публичны только
  `/api/health`, `/api/auth/login`, `/api/auth/register`, `/api/auth/recovery*`.
  Админ-эндпоинты — политика `RequireRole("admin")`.
- **Пароль — только хеш** (PBKDF2, `PasswordHasher` из ASP.NET Core Identity).

## API (итого)

| Метод | URL | Доступ | Тело |
|---|---|---|---|
| GET | `/api/health` | public | — |
| POST | `/api/auth/register` | public | `{ email, login, password }` → `token` |
| POST | `/api/auth/login` | public | `{ login, password }` → `token` |
| POST | `/api/auth/recovery` | public | `{ email }` → `devCode` (только Development) |
| POST | `/api/auth/recovery/resend` | public | `{ email }` |
| POST | `/api/auth/recovery/confirm` | public | `{ email, code, newPassword? }` |
| GET | `/api/auth/me` | user (токен) | — |
| POST | `/api/auth/password` | user (токен) | `{ oldPassword, newPassword }` |
| GET | `/api/admin/users` | admin | — |
| PUT | `/api/admin/users/{id}/roles` | admin | `{ roles: ["user"\|"admin"] }` |

Ошибки: `{"message": "…"}` — 400/401/403/404/409, формулировки совпадают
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

CREATE TABLE IF NOT EXISTS "Roles" (
    "Id"   INTEGER PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT    NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Roles_Name" ON "Roles" ("Name");

CREATE TABLE IF NOT EXISTS "UserRoles" (
    "UserId" INTEGER NOT NULL REFERENCES "Users" ("Id") ON DELETE CASCADE,
    "RoleId" INTEGER NOT NULL REFERENCES "Roles" ("Id") ON DELETE CASCADE,
    PRIMARY KEY ("UserId", "RoleId")
);
CREATE INDEX IF NOT EXISTS "IX_UserRoles_RoleId" ON "UserRoles" ("RoleId");

INSERT OR IGNORE INTO "Roles" ("Name") VALUES ('public');
INSERT OR IGNORE INTO "Roles" ("Name") VALUES ('user');
INSERT OR IGNORE INTO "Roles" ("Name") VALUES ('admin');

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
    USERS ||--o{ USER_ROLES : "имеет"
    ROLES ||--o{ USER_ROLES : "назначена"
    USERS ||--o{ RECOVERY_REQUESTS : "создаёт"
    RECOVERY_REQUESTS ||--o{ RECOVERY_CODES : "выдаёт"

    USERS {
        INTEGER Id PK
        TEXT Email UK
        TEXT Login UK
        TEXT PasswordHash "PBKDF2"
        INTEGER CreatedUtc "ms Unix-эпохи, UTC"
    }
    ROLES {
        INTEGER Id PK
        TEXT Name UK "public / user / admin"
    }
    USER_ROLES {
        INTEGER UserId FK
        INTEGER RoleId FK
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
| `Users` | `Id` | `Email`, `Login`, `PasswordHash`, `CreatedUtc` — прямые атрибуты | ✅ |
| `Roles` | `Id` | `Name` — атрибут роли | ✅ |
| `UserRoles` | `(UserId, RoleId)` | нет неключевых атрибутов | ✅ |
| `RecoveryRequests` | `Id` | `UserId` (ИК), `CreatedUtc`, `VerifiedUtc` | ✅ |
| `RecoveryCodes` | `Id` | `RequestId` (ИК), `CodeHash`, `IssuedUtc`, `ExpiresUtc`, `UsedUtc` | ✅ |

## Тестирование

Прогон из 19 сценариев против живого API на чистой БД (все пройдены):
health без токена → 200; `/me` без токена → 401; регистрация → 200 + token;
вход → 200 + token; `/me` с токеном → 200 (роли `user`); `/api/admin/users`
с токеном user → 403; вход demo-admin → 200 + token; `/api/admin/users`
с токеном admin → 200; `PUT roles` (user→admin) → 200; повторный вход →
админ-доступ открыт; возврат роли → 200; смена пароля → 200;
старый пароль → 401, новый → 200; восстановление + resend + confirm (404/200);
некорректный токен → 401; CORS preflight → 204.

## Примечания

- Фронтенд не менялся (подключение к API — отдельный шаг, `TODO` сохранены);
  контракт токена задокументирован в README.
- Демо-администратор `admin` / `admin123` сеется автоматически, только
  если БД пустая (первый запуск); блок посева помечен в `Program.cs`.
- JWT-секрет лежит в `appsettings.json` (dev) — в Production брать
  из секретного хранилища.
- Старая БД с `user_version < 2` пересоздаётся автоматически при старте
  (`DatabaseInitializer`).
