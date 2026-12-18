-- ============================================================
-- 02_create_tables.sql
-- Создание таблиц базы данных «Calculator 2» (3НФ)
-- СУБД: SQLite 3
-- ============================================================
--
-- Схема (3НФ), пять таблиц:
--
--   Users            — пользователи сайта
--   Roles            — роли (public / user / admin)
--   UserRoles        — связь «пользователь — роль» (M:N, составной ключ)
--   RecoveryRequests — запросы восстановления пароля (1 пользователь — N запросов)
--   RecoveryCodes    — одноразовые коды восстановления (1 запрос — N кодов)
--
-- Соглашение по времени: все временные метки — INTEGER,
-- миллисекунды Unix-эпохи, UTC (единый формат для EF Core и SQL).
--
-- Скрипт идемпотентен (IF NOT EXISTS / INSERT OR IGNORE):
-- можно применять повторно. Скрипт выполняется приложением
-- автоматически при старте, поэтому DROP TABLE не используется.
--
-- Версия схемы хранится в PRAGMA user_version (ставит её
-- DatabaseInitializer при старте приложения). Старая неверсионированная
-- схема автоматически пересоздаётся (dev-миграция).

PRAGMA foreign_keys = ON;

-- ------------------------------------------------------------
-- Таблица пользователей
-- PK: Id
-- Уникальные идентификаторы входа: Email, Login
-- PasswordHash — хеш пароля (PBKDF2), пароль в открытом виде
-- в БД не хранится
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS "Users" (
    "Id"           INTEGER PRIMARY KEY AUTOINCREMENT,
    "Email"        TEXT    NOT NULL,
    "Login"        TEXT    NOT NULL,
    "PasswordHash" TEXT    NOT NULL,
    "CreatedUtc"   INTEGER NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Email" ON "Users" ("Email");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Login" ON "Users" ("Login");

-- ------------------------------------------------------------
-- Таблица ролей
-- PK: Id
-- Name — имя роли (уникальное): public / user / admin
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS "Roles" (
    "Id"   INTEGER PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT    NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_Roles_Name" ON "Roles" ("Name");

-- ------------------------------------------------------------
-- Таблица связи «пользователь — роль» (M:N)
-- PK: (UserId, RoleId) — составной ключ, неключевых атрибутов нет
-- FK: UserId -> Users.Id, RoleId -> Roles.Id (оба CASCADE)
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS "UserRoles" (
    "UserId" INTEGER NOT NULL REFERENCES "Users" ("Id") ON DELETE CASCADE,
    "RoleId" INTEGER NOT NULL REFERENCES "Roles" ("Id") ON DELETE CASCADE,
    PRIMARY KEY ("UserId", "RoleId")
);

CREATE INDEX IF NOT EXISTS "IX_UserRoles_RoleId" ON "UserRoles" ("RoleId");

-- Базовые роли (идемпотентно)
INSERT OR IGNORE INTO "Roles" ("Name") VALUES ('public');
INSERT OR IGNORE INTO "Roles" ("Name") VALUES ('user');
INSERT OR IGNORE INTO "Roles" ("Name") VALUES ('admin');

-- ------------------------------------------------------------
-- Таблица запросов восстановления пароля
-- PK: Id
-- FK: UserId -> Users.Id (CASCADE)
-- VerifiedUtc NULL, пока ни один код запроса не подтверждён
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS "RecoveryRequests" (
    "Id"          INTEGER PRIMARY KEY AUTOINCREMENT,
    "UserId"      INTEGER NOT NULL REFERENCES "Users" ("Id") ON DELETE CASCADE,
    "CreatedUtc"  INTEGER NOT NULL,
    "VerifiedUtc" INTEGER
);

CREATE INDEX IF NOT EXISTS "IX_RecoveryRequests_UserId" ON "RecoveryRequests" ("UserId");

-- ------------------------------------------------------------
-- Таблица кодов восстановления
-- PK: Id
-- FK: RequestId -> RecoveryRequests.Id (CASCADE)
-- CodeHash — SHA-256 (hex) самого кода: в БД хранится только хеш
-- UsedUtc NULL, пока код не был использован (код одноразовый)
-- ------------------------------------------------------------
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
