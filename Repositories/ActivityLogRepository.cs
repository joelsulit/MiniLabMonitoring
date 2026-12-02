using System.Data;
using Npgsql;
using MiniLabMonitoring.Data;
using MiniLabMonitoring.Helpers;
using static MiniLabMonitoring.Data.Sql;

namespace MiniLabMonitoring.Repositories;

// [OOP: Structure] REPOSITORY LAYER: the only place that writes SQL for the activity log. No business rules here.
// [OOP: Abstraction] Callers just say LogAsync("EQUIPMENT_REGISTERED", ...) and never see the INSERT statement.
public class ActivityLogRepository
{
    private static string? Cut(string? s, int max) => s is null ? null : (s.Length <= max ? s : s[..max]);

    /// <summary>Writes a log row inside an existing transaction. Never pass passwords or connection strings here.</summary>
    public static Task LogAsync(NpgsqlConnection conn, NpgsqlTransaction? tx, string action, string? entityType = null,
        int? entityId = null, int? laboratoryId = null, string? oldValue = null, string? newValue = null, string? details = null) =>
        ExecAsync(conn, tx, """
            INSERT INTO activity_logs (user_id, action, entity_type, entity_id, laboratory_id, old_value, new_value, details)
            VALUES (@u, @a, @et, @eid, @lab, @o, @n, @d)
            """,
            P("u", Session.CurrentUser?.UserId), P("a", action), P("et", entityType), P("eid", entityId),
            P("lab", laboratoryId), P("o", Cut(oldValue, 255)), P("n", Cut(newValue, 255)), P("d", Cut(details, 500)));

    public static async Task LogAsync(string action, string? entityType = null, int? entityId = null,
        int? laboratoryId = null, string? oldValue = null, string? newValue = null, string? details = null)
    {
        await using var conn = await DatabaseConnection.OpenAsync();
        await LogAsync(conn, null, action, entityType, entityId, laboratoryId, oldValue, newValue, details);
    }

    public Task<DataTable> SearchAsync(string? q, DateOnly? fromDate, DateOnly? to, int? userId) =>
        TableAsync("""
            SELECT to_char(a.logged_at, 'YYYY-MM-DD HH24:MI:SS') AS "When",
                   COALESCE(u.username, '(none)') AS "User",
                   a.action AS "Action",
                   COALESCE(a.entity_type, '') AS "Entity",
                   a.entity_id AS "Entity Id",
                   COALESCE(l.laboratory_name, '') AS "Laboratory",
                   COALESCE(a.old_value, '') AS "Old Value",
                   COALESCE(a.new_value, '') AS "New Value",
                   COALESCE(a.details, '') AS "Details"
            FROM activity_logs a
            LEFT JOIN users u ON u.user_id = a.user_id
            LEFT JOIN laboratories l ON l.laboratory_id = a.laboratory_id
            WHERE (@q::text IS NULL OR a.action ILIKE @q OR COALESCE(a.details, '') ILIKE @q OR COALESCE(u.username, '') ILIKE @q)
              AND (@from::date IS NULL OR a.logged_at >= @from::date)
              AND (@to::date IS NULL OR a.logged_at < @to::date + 1)
              AND (@uid::int IS NULL OR a.user_id = @uid)
            ORDER BY a.logged_at DESC, a.log_id DESC
            LIMIT 500
            """, P("q", q), P("from", fromDate), P("to", to), P("uid", userId));

    /// <summary>History of one record (e.g. every status change of a technical report).</summary>
    public Task<DataTable> GetHistoryAsync(string entityType, int entityId) =>
        TableAsync("""
            SELECT to_char(a.logged_at, 'YYYY-MM-DD HH24:MI') AS "When",
                   COALESCE(u.username, '(none)') AS "User",
                   a.action AS "Action",
                   COALESCE(a.old_value, '') AS "From",
                   COALESCE(a.new_value, '') AS "To",
                   COALESCE(a.details, '') AS "Details"
            FROM activity_logs a
            LEFT JOIN users u ON u.user_id = a.user_id
            WHERE a.entity_type = @t AND a.entity_id = @id
            ORDER BY a.logged_at, a.log_id
            """, P("t", entityType), P("id", entityId));
}
