using System.Data;
using Npgsql;
using MiniLabMonitoring.Models;

namespace MiniLabMonitoring.Data;

// [OOP: Abstraction] Small helper methods (TableAsync, ExecAsync, ScalarAsync) so repositories stay short and every query is parameterized.
/// <summary>Small ADO.NET helpers shared by every repository. All queries use parameters (never string concatenation).</summary>
public static class Sql
{
    public static NpgsqlParameter P(string name, object? value) => new(name, value ?? DBNull.Value);

    // ---- queries that open their own connection ----
    public static async Task<DataTable> TableAsync(string sql, params NpgsqlParameter[] ps)
    {
        await using var conn = await DatabaseConnection.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddRange(ps);
        await using var reader = await cmd.ExecuteReaderAsync();
        var table = new DataTable();
        table.Load(reader);
        return table;
    }

    public static async Task<int> ExecAsync(string sql, params NpgsqlParameter[] ps)
    {
        await using var conn = await DatabaseConnection.OpenAsync();
        return await ExecAsync(conn, null, sql, ps);
    }

    public static async Task<T?> ScalarAsync<T>(string sql, params NpgsqlParameter[] ps)
    {
        await using var conn = await DatabaseConnection.OpenAsync();
        return await ScalarAsync<T>(conn, null, sql, ps);
    }

    // ---- statements that join an existing connection / transaction ----
    public static async Task<int> ExecAsync(NpgsqlConnection conn, NpgsqlTransaction? tx, string sql, params NpgsqlParameter[] ps)
    {
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddRange(ps);
        return await cmd.ExecuteNonQueryAsync();
    }

    public static async Task<T?> ScalarAsync<T>(NpgsqlConnection conn, NpgsqlTransaction? tx, string sql, params NpgsqlParameter[] ps)
    {
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddRange(ps);
        object? value = await cmd.ExecuteScalarAsync();
        if (value is null || value is DBNull) return default;
        return (T)Convert.ChangeType(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T));
    }

    // ---- lookups ----
    public static async Task<List<LookupItem>> LookupAsync(string sql, params NpgsqlParameter[] ps)
    {
        var table = await TableAsync(sql, ps);
        return table.Rows.Cast<DataRow>().Select(r => new LookupItem(Convert.ToInt32(r[0]), Convert.ToString(r[1]) ?? "")).ToList();
    }

    public static async Task<List<string>> StringsAsync(string sql, params NpgsqlParameter[] ps)
    {
        var table = await TableAsync(sql, ps);
        return table.Rows.Cast<DataRow>().Select(r => Convert.ToString(r[0]) ?? "").ToList();
    }

    // ---- error classification ----
    public static bool IsUniqueViolation(Exception ex) => ex is PostgresException { SqlState: "23505" };
    public static bool IsForeignKeyViolation(Exception ex) => ex is PostgresException { SqlState: "23503" };

    // ---- DataRow readers (null-safe) ----
    public static string? ColStr(DataRow r, string col) => r.IsNull(col) ? null : Convert.ToString(r[col]);
    public static int ColInt(DataRow r, string col) => Convert.ToInt32(r[col]);
    public static int? ColNInt(DataRow r, string col) => r.IsNull(col) ? null : Convert.ToInt32(r[col]);
    public static decimal? ColDec(DataRow r, string col) => r.IsNull(col) ? null : Convert.ToDecimal(r[col]);
    public static bool ColBool(DataRow r, string col) => !r.IsNull(col) && Convert.ToBoolean(r[col]);
    public static DateTime? ColStamp(DataRow r, string col) => r.IsNull(col) ? null : Convert.ToDateTime(r[col]);

    public static DateOnly? ColDate(DataRow r, string col)
    {
        if (r.IsNull(col)) return null;
        return r[col] switch
        {
            DateOnly d => d,
            DateTime dt => DateOnly.FromDateTime(dt),
            _ => null
        };
    }

    public static TimeOnly ColTime(DataRow r, string col) => r[col] switch
    {
        TimeOnly t => t,
        TimeSpan ts => TimeOnly.FromTimeSpan(ts),
        _ => TimeOnly.MinValue
    };
}
