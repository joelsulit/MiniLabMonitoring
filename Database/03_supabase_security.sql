-- =====================================================================
-- File 3 of 3 (SUPABASE ONLY): run AFTER 01_schema_and_seed.sql and 02_schedule_import.sql
-- Paste into Supabase > SQL Editor > New query > Run.
-- =====================================================================
-- WHY: Supabase automatically publishes every table in the "public" schema through a web API
-- that anyone can call with your project's public (anon) key. Without this script, the user
-- table (including password hashes) could be read from the internet. The desktop app does not use
-- that API: it connects straight to PostgreSQL, so locking the API out costs nothing.

-- 1. Row Level Security on every table: the web API roles get no rows.
DO $$
DECLARE t record;
BEGIN
    FOR t IN SELECT tablename FROM pg_tables WHERE schemaname = 'public' LOOP
        EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY', t.tablename);
    END LOOP;
END $$;

-- 2. Take away every privilege from the web API roles (tables, views and sequences).
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM anon, authenticated;
REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM anon, authenticated;
ALTER DEFAULT PRIVILEGES FOR ROLE postgres IN SCHEMA public REVOKE ALL ON TABLES FROM anon, authenticated;
ALTER DEFAULT PRIVILEGES FOR ROLE postgres IN SCHEMA public REVOKE ALL ON SEQUENCES FROM anon, authenticated;

-- 3. Store and show times in Philippine time (Supabase servers run on UTC, which would show times 8 hours behind).
ALTER ROLE postgres SET timezone TO 'Asia/Manila';

-- 4. The staging table is only needed during the import.
-- DROP TABLE IF EXISTS schedule_import_staging;

-- ---------------------------------------------------------------------
-- OPTIONAL but recommended when the app will run on computers other than yours:
-- a limited login for the app instead of the all-powerful "postgres" login.
-- It cannot delete users, activity logs or equipment history, even if someone opens the connection by hand.
-- Remove the leading "-- " from the lines below, set a long random password, and run them.
-- Then use  Username = lab_app.YOUR_PROJECT_REF  in appsettings.json.
-- ---------------------------------------------------------------------
-- CREATE ROLE lab_app LOGIN PASSWORD 'CHANGE_ME_TO_A_LONG_RANDOM_PASSWORD';
-- GRANT USAGE ON SCHEMA public TO lab_app;
-- GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO lab_app;
-- GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO lab_app;
-- REVOKE DELETE ON users, activity_logs, equipment_status FROM lab_app;
-- ALTER ROLE lab_app SET timezone TO 'Asia/Manila';
-- DO $$
-- DECLARE t record;
-- BEGIN
--     FOR t IN SELECT tablename FROM pg_tables WHERE schemaname = 'public' LOOP
--         EXECUTE format('CREATE POLICY app_full_access ON public.%I FOR ALL TO lab_app USING (true) WITH CHECK (true)', t.tablename);
--     END LOOP;
-- END $$;
