# Схема базы данных «Calculator 2»

СУБД: **SQLite 3** (файл `calculator2.db`).
Все временные метки хранятся как `INTEGER` — **миллисекунды Unix-эпохи, UTC**
(единый формат для Entity Framework и чистого SQL, корректная сортировка).

## ER-схема

```mermaid
erDiagram
    USERS ||--o{ USER_ROLES : "имеет"
    ROLES ||--o{ USER_ROLES : "назначена"
    USERS ||--o{ RECOVERY_REQUESTS : "создаёт"
    RECOVERY_REQUESTS ||--o{ RECOVERY_CODES : "выдаёт"

    USERS {
        INTEGER Id PK "суррогатный ключ"
        TEXT Email UK "уникальный, для входа/восстановления"
        TEXT Login UK "уникальный, для входа"
        TEXT PasswordHash "PBKDF2, пароль в открытом виде не хранится"
        INTEGER CreatedUtc "ms Unix-эпохи, UTC"
    }
    ROLES {
        INTEGER Id PK
        TEXT Name UK "public / user / admin"
    }
    USER_ROLES {
        INTEGER UserId FK "Users.Id, ON DELETE CASCADE"
        INTEGER RoleId FK "Roles.Id, ON DELETE CASCADE"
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
```

`USER_ROLES` — таблица связи M:N с составным ключом `(UserId, RoleId)`
(на диаграмме оба поля — FK).

## Скрипты создания БД

| Скрипт | Назначение |
|---|---|
| [`scripts/database/01_create_database.sql`](../scripts/database/01_create_database.sql) | инициализация БД (в SQLite — файл; включение WAL) |
| [`scripts/database/02_create_tables.sql`](../scripts/database/02_create_tables.sql) | DDL: таблицы, индексы, базовые роли (идемпотентный) |

Приложение применяет оба скрипта **автоматически при старте**
(`Services/DatabaseInitializer.cs`), поэтому схема в БД всегда совпадает
со скриптами в репозитории. Версия схемы — `PRAGMA user_version`
(сейчас `2`: v2 добавляет `Roles` и `UserRoles`). Ручной запуск:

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
| `Users` | `Id` | `Email`, `Login`, `PasswordHash`, `CreatedUtc` | прямые атрибуты пользователя; от `Email`/`Login` не зависят другие данные (уникальные индексы) | ✅ |
| `Roles` | `Id` | `Name` | имя роли — атрибут самой роли; описаний/прав ролей отдельно нет (уникальный индекс) | ✅ |
| `UserRoles` | `(UserId, RoleId)` | — (неключевых атрибутов нет) | связь M:N без лишних данных | ✅ |
| `RecoveryRequests` | `Id` | `UserId` (ИК), `CreatedUtc`, `VerifiedUtc` | зависят только от `Id` запроса; данные пользователя не дублируются | ✅ |
| `RecoveryCodes` | `Id` | `RequestId` (ИК), `CodeHash`, `IssuedUtc`, `ExpiresUtc`, `UsedUtc` | зависят только от `Id` кода; данные запроса/пользователя не дублируются | ✅ |

Ключевые свойства схемы:

- **Декомпозиция «запрос → код» (1:N)**: один запрос восстановления
  может иметь несколько кодов (сценарий «Переправить код»); старый код
  помечается использованным, новый выдаётся.
- **Роли (M:N)**: пользователь может иметь несколько ролей
  (на практике `user` и/или `admin`); роль `public` — псевдоним
  для анонимных (неавторизованных) обращений и пользователю не назначается.
  Назначения ролей — отдельное отношение без дублирования данных.
- **Нет транзитивных зависимостей**: ни в одной таблице нет атрибута,
  который зависел бы от неключевого атрибута другой строки
  (email/логин пользователя хранятся только в `Users`).
- **Целостность**: `ON DELETE CASCADE` — удаление пользователя каскадно
  удаляет его роли-назначения, запросы и коды; уникальные индексы
  `Email`, `Login`, `CodeHash`, `Role.Name`.
- **Безопасность**: в `Users` — PBKDF2-хеш пароля, в `RecoveryCodes` —
  SHA-256-хеш кода; секреты в открытом виде в БД не хранятся.

## Кто как работает с таблицами

| Таблицы | Репозиторий | Технология |
|---|---|---|
| `Users`, `Roles`, `UserRoles` | `Repositories/UsersRepository.cs` | **Entity Framework Core** |
| `RecoveryRequests`, `RecoveryCodes` | `Repositories/SqlRecoveryRepository.cs` | **чистый SQL** (ADO.NET, `Microsoft.Data.Sqlite`, транзакции) |

## Авторизация и роли

- Вход (`POST /api/auth/login`) возвращает **JWT-токен** (HS256,
  клеймы `sub`/`email`/`login`/`role`, срок 60 минут — `Auth:Jwt` в
  `appsettings.json`).
- Каждый авторизуемый запрос несёт заголовок
  `Authorization: Bearer <token>`; без токена — `401`,
  с токеном, но без нужной роли — `403`.
- Защита — default-deny: все `/api/*` требуют токен, публичны только
  `/api/health`, `/api/auth/login`, `/api/auth/register`,
  `/api/auth/recovery*`.
- Административные эндпоинты (`/api/admin/*`) — политика
  `RequireRole("admin")`.
