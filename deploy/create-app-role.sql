-- A database login for the running API that can read and write rows, but cannot
-- change or drop tables. If the API is ever compromised, the damage is limited.
-- Migrations keep using the "postgres" login.
--
-- Run once in the Supabase SQL editor, AFTER the first migration.
-- Replace the password there. Do not save the real one in this file.

CREATE ROLE finance_app LOGIN PASSWORD 'replace-with-a-long-random-password';

GRANT USAGE ON SCHEMA finance TO finance_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA finance TO finance_app;

-- Tables added by later migrations get the same rights automatically.
ALTER DEFAULT PRIVILEGES IN SCHEMA finance
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO finance_app;

-- The API never needs the migration history.
REVOKE ALL ON finance.__ef_migrations_history FROM finance_app;
