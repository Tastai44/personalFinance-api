-- A database login for the running API that can read and write rows, but cannot
-- change or drop tables. If the API is ever compromised, the damage is limited.
-- Migrations keep using the "postgres" login.
--
-- Run once in the Supabase SQL editor, AFTER the first migration, logged in as "postgres".
-- Replace the password there. Do not save the real one in this file, and delete the
-- query from the SQL editor afterwards.
--
-- To change the password later: ALTER ROLE finance_app PASSWORD '<new password>';

-- One transaction: if anything fails, nothing is changed and the script can be run again.
BEGIN;

DO $$
DECLARE
    app_password text := 'replace-with-a-long-random-password';
BEGIN
    IF app_password LIKE 'replace-%' OR length(app_password) < 32 THEN
        RAISE EXCEPTION 'Set app_password to your own random password of 32+ characters first.';
    END IF;

    EXECUTE format('CREATE ROLE finance_app LOGIN PASSWORD %L', app_password);
END $$;

GRANT USAGE ON SCHEMA finance TO finance_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA finance TO finance_app;

-- Tables added by later migrations get the same rights automatically.
ALTER DEFAULT PRIVILEGES IN SCHEMA finance
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO finance_app;

-- The API never needs the migration history.
REVOKE ALL ON finance.__ef_migrations_history FROM finance_app;

COMMIT;

-- Expected result: true, false, false.
SELECT
    has_table_privilege('finance_app', 'finance.users', 'SELECT')
        AND has_table_privilege('finance_app', 'finance.users', 'INSERT')
        AND has_table_privilege('finance_app', 'finance.users', 'UPDATE')
        AND has_table_privilege('finance_app', 'finance.users', 'DELETE') AS can_use_rows,
    has_schema_privilege('finance_app', 'finance', 'CREATE') AS can_create_tables,
    has_table_privilege('finance_app', 'finance.__ef_migrations_history', 'SELECT') AS can_read_history;
