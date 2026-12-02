using System.Data;
using MiniLabMonitoring.Data;
using MiniLabMonitoring.Models;
using static MiniLabMonitoring.Data.Sql;

namespace MiniLabMonitoring.Repositories;

public record LoginRecord(int UserId, string Username, string? PasswordHash, string FirstName, string? MiddleInitial,
    string LastName, string? Suffix, string? PositionTitle, bool IsActive, bool MustChange, string? RoleName);

// [OOP: Structure] REPOSITORY LAYER: all SQL for users, roles and laboratory access. Parameterized queries only (no string-built SQL).
// [OOP: Abstraction] The services ask for 'the user named X' and do not know which tables or columns hold it.
public class UserRepository
{
    private const string UserSelect = """
        SELECT u.user_id, u.username, u.password_hash, u.first_name, u.middle_initial, u.last_name, u.suffix,
               u.position_title, u.is_active, u.must_change_password, r.role_name
        FROM users u LEFT JOIN roles r ON r.role_id = u.role_id
        """;

    private static LoginRecord Map(DataRow r) => new(
        ColInt(r, "user_id"), ColStr(r, "username")!, ColStr(r, "password_hash"), ColStr(r, "first_name")!,
        ColStr(r, "middle_initial"), ColStr(r, "last_name")!, ColStr(r, "suffix"), ColStr(r, "position_title"),
        ColBool(r, "is_active"), ColBool(r, "must_change_password"), ColStr(r, "role_name"));

    public async Task<LoginRecord?> GetByUsernameAsync(string username)
    {
        var t = await TableAsync(UserSelect + " WHERE LOWER(u.username) = LOWER(@u)", P("u", username));
        return t.Rows.Count == 0 ? null : Map(t.Rows[0]);
    }

    public async Task<LoginRecord?> GetByIdAsync(int id)
    {
        var t = await TableAsync(UserSelect + " WHERE u.user_id = @id", P("id", id));
        return t.Rows.Count == 0 ? null : Map(t.Rows[0]);
    }

    public async Task<int> CountAdminsWithoutPasswordAsync() =>
        await ScalarAsync<int>("""
            SELECT COUNT(*) FROM users u JOIN roles r ON r.role_id = u.role_id
            WHERE r.role_name = 'System Administrator' AND u.is_active AND u.password_hash IS NULL
            """);

    public Task<int> SetFirstAdminPasswordAsync(string hash) =>
        ExecAsync("""
            UPDATE users SET password_hash = @h, must_change_password = FALSE
            WHERE password_hash IS NULL AND is_active
              AND role_id = (SELECT role_id FROM roles WHERE role_name = 'System Administrator')
            """, P("h", hash));

    public async Task<int[]> GetLabIdsAsync(int userId)
    {
        var t = await TableAsync("SELECT laboratory_id FROM user_laboratories WHERE user_id = @id ORDER BY laboratory_id", P("id", userId));
        return t.Rows.Cast<DataRow>().Select(r => Convert.ToInt32(r[0])).ToArray();
    }

    public Task TouchLoginAsync(int userId) =>
        ExecAsync("UPDATE users SET last_login_at = CURRENT_TIMESTAMP WHERE user_id = @id", P("id", userId));

    public Task<DataTable> SearchAsync(string? q, int? roleId, string? status) =>
        TableAsync("""
            SELECT u.user_id AS id,
                   u.username AS "Username",
                   u.first_name || COALESCE(' ' || NULLIF(u.middle_initial, '') || '.', '') || ' ' || u.last_name
                       || COALESCE(' ' || u.suffix, '') AS "Name",
                   COALESCE(u.position_title, '') AS "Position",
                   COALESCE(r.role_name, '(pending)') AS "Role",
                   CASE WHEN u.is_active THEN 'Active' WHEN u.role_id IS NULL THEN 'Pending' ELSE 'Inactive' END AS "Status",
                   COALESCE((SELECT string_agg(l.laboratory_name, ', ' ORDER BY l.laboratory_id)
                             FROM user_laboratories ul JOIN laboratories l ON l.laboratory_id = ul.laboratory_id
                             WHERE ul.user_id = u.user_id), '') AS "Laboratories",
                   COALESCE(to_char(u.last_login_at, 'YYYY-MM-DD HH24:MI'), 'never') AS "Last Login"
            FROM users u LEFT JOIN roles r ON r.role_id = u.role_id
            WHERE (@q::text IS NULL OR u.username ILIKE @q OR u.first_name ILIKE @q OR u.last_name ILIKE @q)
              AND (@role::int IS NULL OR u.role_id = @role)
              AND (@status::text IS NULL OR
                   (CASE WHEN u.is_active THEN 'Active' WHEN u.role_id IS NULL THEN 'Pending' ELSE 'Inactive' END) = @status)
            ORDER BY u.last_name, u.first_name
            """, P("q", q), P("role", roleId), P("status", status));

    public Task<bool> UsernameExistsAsync(string username) =>
        ScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM users WHERE LOWER(username) = LOWER(@u))", P("u", username));

    public Task<int> CountActiveAdminsAsync() =>
        ScalarAsync<int>("""
            SELECT COUNT(*) FROM users u JOIN roles r ON r.role_id = u.role_id
            WHERE r.role_name = 'System Administrator' AND u.is_active
            """);

    public Task<int> InsertAsync(string username, string hash, string first, string? mi, string last, string? suffix,
                                 string? position, int? roleId, bool isActive) =>
        DatabaseConnection.InTransactionAsync(async (conn, tx) =>
        {
            int id = await ScalarAsync<int>(conn, tx, """
                INSERT INTO users (username, password_hash, first_name, middle_initial, last_name, suffix, position_title,
                                   role_id, is_active, must_change_password)
                VALUES (@u, @h, @f, @m, @l, @s, @p, @r, @a, TRUE) RETURNING user_id
                """, P("u", username), P("h", hash), P("f", first), P("m", mi), P("l", last), P("s", suffix),
                P("p", position), P("r", roleId), P("a", isActive));
            await ActivityLogRepository.LogAsync(conn, tx, "USER_CREATED", "user", id, null, null, username, $"Created account {username}");
            return id;
        });

    public Task UpdateAsync(int id, string first, string? mi, string last, string? suffix, string? position, int? roleId, bool isActive) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, """
                UPDATE users SET first_name = @f, middle_initial = @m, last_name = @l, suffix = @s, position_title = @p,
                                 role_id = @r, is_active = @a
                WHERE user_id = @id
                """, P("f", first), P("m", mi), P("l", last), P("s", suffix), P("p", position), P("r", roleId), P("a", isActive), P("id", id));
            await ActivityLogRepository.LogAsync(conn, tx, "USER_UPDATED", "user", id, details: $"Updated account details for user {id}");
        });

    public Task SetActiveAsync(int id, bool active) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, "UPDATE users SET is_active = @a WHERE user_id = @id", P("a", active), P("id", id));
            await ActivityLogRepository.LogAsync(conn, tx, active ? "USER_ACTIVATED" : "USER_DEACTIVATED", "user", id);
        });

    public Task SetPasswordAsync(int id, string hash, bool mustChange, string logAction) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, "UPDATE users SET password_hash = @h, must_change_password = @m WHERE user_id = @id",
                P("h", hash), P("m", mustChange), P("id", id));
            await ActivityLogRepository.LogAsync(conn, tx, logAction, "user", id);   // never log the password itself
        });

    public Task SetLabsAsync(int userId, int[] labIds) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, "DELETE FROM user_laboratories WHERE user_id = @id", P("id", userId));
            foreach (int labId in labIds)
                await ExecAsync(conn, tx, "INSERT INTO user_laboratories (user_id, laboratory_id) VALUES (@u, @l)", P("u", userId), P("l", labId));
            await ActivityLogRepository.LogAsync(conn, tx, "USER_LABS_CHANGED", "user", userId, details: $"Laboratory access set to {labIds.Length} laboratory(ies)");
        });

    public Task<List<LookupItem>> GetRolesAsync() => LookupAsync("SELECT role_id, role_name FROM roles ORDER BY role_id");

    public Task<List<LookupItem>> GetTechnicianLookupAsync() =>
        LookupAsync("""
            SELECT u.user_id, u.first_name || ' ' || u.last_name
            FROM users u JOIN roles r ON r.role_id = u.role_id
            WHERE r.role_name = 'VITS Officer' AND u.is_active
            ORDER BY u.last_name, u.first_name
            """);

    public Task<DataTable> GetActivityAsync(int userId) =>
        TableAsync("""
            SELECT to_char(logged_at, 'YYYY-MM-DD HH24:MI:SS') AS "When", action AS "Action",
                   COALESCE(entity_type, '') AS "Entity", COALESCE(details, '') AS "Details"
            FROM activity_logs WHERE user_id = @id ORDER BY logged_at DESC LIMIT 300
            """, P("id", userId));
}
