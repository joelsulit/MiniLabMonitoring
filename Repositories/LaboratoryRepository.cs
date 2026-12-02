using System.Data;
using MiniLabMonitoring.Data;
using MiniLabMonitoring.Models;
using static MiniLabMonitoring.Data.Sql;

namespace MiniLabMonitoring.Repositories;

// [OOP: Structure] REPOSITORY LAYER: all SQL for laboratories. Transactions group the data change with its log entry.
public class LaboratoryRepository
{
    public Task<DataTable> GetAllAsync(int[]? labIds) =>
        TableAsync("""
            SELECT l.laboratory_id AS id, l.laboratory_name AS "Laboratory", l.location AS "Location",
                   COALESCE(l.description, '') AS "Description",
                   CASE WHEN l.is_active THEN 'Active' ELSE 'Inactive' END AS "Status",
                   (SELECT COUNT(*) FROM equipment e WHERE e.laboratory_id = l.laboratory_id) AS "Equipment",
                   (SELECT COUNT(*) FROM laboratory_schedules s WHERE s.laboratory_id = l.laboratory_id) AS "Schedules"
            FROM laboratories l
            WHERE (@labs::int[] IS NULL OR l.laboratory_id = ANY(@labs))
            ORDER BY l.laboratory_id
            """, P("labs", labIds));

    public Task<List<LookupItem>> GetLookupAsync(int[]? labIds) =>
        LookupAsync("""
            SELECT laboratory_id, laboratory_name FROM laboratories
            WHERE (@labs::int[] IS NULL OR laboratory_id = ANY(@labs)) ORDER BY laboratory_id
            """, P("labs", labIds));

    public async Task<Laboratory?> GetByIdAsync(int id)
    {
        var t = await TableAsync("SELECT laboratory_id, laboratory_name, location, description, is_active FROM laboratories WHERE laboratory_id = @id", P("id", id));
        if (t.Rows.Count == 0) return null;
        var r = t.Rows[0];
        return new Laboratory(ColInt(r, "laboratory_id"), ColStr(r, "laboratory_name")!, ColStr(r, "location")!, ColStr(r, "description"), ColBool(r, "is_active"));
    }

    public Task<int> InsertAsync(Laboratory lab) =>
        DatabaseConnection.InTransactionAsync(async (conn, tx) =>
        {
            int id = await ScalarAsync<int>(conn, tx, """
                INSERT INTO laboratories (laboratory_name, location, description, is_active)
                VALUES (@n, @l, @d, @a) RETURNING laboratory_id
                """, P("n", lab.LaboratoryName), P("l", lab.Location), P("d", lab.Description), P("a", lab.IsActive));
            await ActivityLogRepository.LogAsync(conn, tx, "LABORATORY_CREATED", "laboratory", id, id, null, lab.LaboratoryName);
            return id;
        });

    public Task UpdateAsync(Laboratory lab) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, """
                UPDATE laboratories SET laboratory_name = @n, location = @l, description = @d, is_active = @a
                WHERE laboratory_id = @id
                """, P("n", lab.LaboratoryName), P("l", lab.Location), P("d", lab.Description), P("a", lab.IsActive), P("id", lab.LaboratoryId));
            await ActivityLogRepository.LogAsync(conn, tx, "LABORATORY_UPDATED", "laboratory", lab.LaboratoryId, lab.LaboratoryId, null, lab.LaboratoryName);
        });

    public Task AssignEquipmentAsync(int equipmentId, int fromLabId, int toLabId, string assetTag) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, "UPDATE equipment SET laboratory_id = @l WHERE equipment_id = @e", P("l", toLabId), P("e", equipmentId));
            await ActivityLogRepository.LogAsync(conn, tx, "EQUIPMENT_ASSIGNED", "equipment", equipmentId, toLabId,
                fromLabId.ToString(), toLabId.ToString(), $"Moved {assetTag} to laboratory {toLabId}");
        });
}
