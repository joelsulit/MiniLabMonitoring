using Npgsql;

namespace MiniLabMonitoring.Data;

// [OOP: Structure] Start-up check only: can we reach the database, and do the tables exist?
/// <summary>Start-up check: can we reach PostgreSQL, and were the SQL scripts already run?</summary>
public static class DatabaseInitializer
{
    public static async Task<(bool Ok, string Message)> CheckAsync()
    {
        try
        {
            await using var conn = await DatabaseConnection.OpenAsync();
            await using var cmd = new NpgsqlCommand(
                "SELECT to_regclass('public.users') IS NOT NULL AND to_regclass('public.laboratory_schedules') IS NOT NULL", conn);
            bool tablesExist = (bool)(await cmd.ExecuteScalarAsync() ?? false);
            return tablesExist
                ? (true, "OK")
                : (false, "Connected to PostgreSQL, but the tables are missing.\n\nRun Database/01_schema_and_seed.sql and then Database/02_schedule_import.sql (see README.md).");
        }
        catch (NpgsqlException)
        {
            return (false, "Cannot connect to PostgreSQL.\n\nCheck that the server is running and that the Host, Port, Database, Username and Password in appsettings.json (or the PLV_DB_* environment variables) are correct.");
        }
    }
}
