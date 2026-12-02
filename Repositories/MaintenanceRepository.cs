using System.Data;
using MiniLabMonitoring.Data;
using MiniLabMonitoring.Models;
using static MiniLabMonitoring.Data.Sql;

namespace MiniLabMonitoring.Repositories;

// [OOP: Structure] REPOSITORY LAYER: all SQL for maintenance. InsertAsync is one transaction that saves the record,
// moves the linked report to In Progress and (optionally) adds a new equipment status row.
public class MaintenanceRepository
{
    public Task<DataTable> SearchAsync(string? q, int? labId, string? type, string? status, int? equipmentId, int? reportId, int[]? labIds) =>
        TableAsync("""
            SELECT m.maintenance_id AS id, '#' || m.maintenance_id AS "Record", l.laboratory_name AS "Laboratory",
                   e.asset_tag AS "Asset Tag", e.equipment_name AS "Equipment", m.maintenance_type AS "Type",
                   m.maintenance_status AS "Status", COALESCE(t.first_name || ' ' || t.last_name, '') AS "Assigned To",
                   COALESCE('#' || m.report_id, '') AS "Report", m.cost AS "Cost",
                   to_char(m.started_at, 'YYYY-MM-DD') AS "Started", COALESCE(to_char(m.completed_at, 'YYYY-MM-DD'), '') AS "Completed",
                   m.description AS "Description", COALESCE(m.result, '') AS "Result"
            FROM maintenance_records m
            JOIN equipment e ON e.equipment_id = m.equipment_id
            JOIN laboratories l ON l.laboratory_id = e.laboratory_id
            LEFT JOIN users t ON t.user_id = m.technician_id
            WHERE (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs))
              AND (@lab::int IS NULL OR e.laboratory_id = @lab)
              AND (@type::text IS NULL OR m.maintenance_type = @type)
              AND (@status::text IS NULL OR m.maintenance_status = @status)
              AND (@eq::int IS NULL OR m.equipment_id = @eq)
              AND (@rep::int IS NULL OR m.report_id = @rep)
              AND (@q::text IS NULL OR e.asset_tag ILIKE @q OR e.equipment_name ILIKE @q OR m.description ILIKE @q)
            ORDER BY CASE m.maintenance_status WHEN 'In Progress' THEN 1 WHEN 'Scheduled' THEN 2 ELSE 3 END, m.started_at DESC
            """, P("labs", labIds), P("lab", labId), P("type", type), P("status", status), P("eq", equipmentId), P("rep", reportId), P("q", q));

    public async Task<MaintenanceRecord?> GetByIdAsync(int id)
    {
        var t = await TableAsync("""
            SELECT maintenance_id, equipment_id, report_id, technician_id, maintenance_type, maintenance_status, description,
                   action_taken, result, cost, started_at, completed_at
            FROM maintenance_records WHERE maintenance_id = @id
            """, P("id", id));
        if (t.Rows.Count == 0) return null;
        var r = t.Rows[0];
        return new MaintenanceRecord(
            ColInt(r, "maintenance_id"), ColInt(r, "equipment_id"), ColNInt(r, "report_id"), ColNInt(r, "technician_id"),
            ColStr(r, "maintenance_type")!, ColStr(r, "maintenance_status")!, ColStr(r, "description")!,
            ColStr(r, "action_taken"), ColStr(r, "result"), ColDec(r, "cost") ?? 0,
            ColStamp(r, "started_at") ?? DateTime.Now, ColStamp(r, "completed_at"));
    }

    public Task<int> CountCompletedForReportAsync(int reportId) =>
        ScalarAsync<int>("SELECT COUNT(*) FROM maintenance_records WHERE report_id = @r AND maintenance_status = 'Completed'", P("r", reportId));

    public Task<int> GetEquipmentIdOfReportAsync(int reportId) =>
        ScalarAsync<int>("SELECT equipment_id FROM technical_reports WHERE report_id = @r", P("r", reportId));

    /// <summary>
    /// One transaction: the maintenance record, the linked report moving to "In Progress",
    /// and (optionally) a new equipment status row. If any step fails, nothing is saved.
    /// </summary>
    public Task<int> InsertAsync(MaintenanceRecord m, int labId, string? newCondition, string? newAvailability, int userId) =>
        DatabaseConnection.InTransactionAsync(async (conn, tx) =>
        {
            int id = await ScalarAsync<int>(conn, tx, """
                INSERT INTO maintenance_records (equipment_id, report_id, technician_id, maintenance_type, maintenance_status,
                                                 description, action_taken, result, cost, completed_at)
                VALUES (@eq, @rep, @tech, @type, @status, @desc, @act, @res, @cost,
                        CASE WHEN @status = 'Completed' THEN CURRENT_TIMESTAMP ELSE NULL END)
                RETURNING maintenance_id
                """, P("eq", m.EquipmentId), P("rep", m.ReportId), P("tech", m.TechnicianId), P("type", m.MaintenanceType),
                P("status", m.MaintenanceStatus), P("desc", m.Description), P("act", m.ActionTaken), P("res", m.Result), P("cost", m.Cost));

            if (m.ReportId != null)
            {
                int moved = await ExecAsync(conn, tx, """
                    UPDATE technical_reports SET status = 'In Progress', updated_at = CURRENT_TIMESTAMP
                    WHERE report_id = @r AND status IN ('Pending', 'Reviewing')
                    """, P("r", m.ReportId));
                if (moved > 0)
                    await ActivityLogRepository.LogAsync(conn, tx, "REPORT_STATUS_CHANGED", "technical_report", m.ReportId, labId, "Pending/Reviewing", "In Progress",
                        "Moved automatically when maintenance was recorded");
            }

            await ChangeEquipmentStatusAsync(conn, tx, m.EquipmentId, labId, newCondition, newAvailability, $"Maintenance #{id}: {m.MaintenanceType}", userId);
            await ActivityLogRepository.LogAsync(conn, tx, "MAINTENANCE_RECORDED", "maintenance", id, labId, null, m.MaintenanceStatus,
                $"{m.MaintenanceType} on equipment {m.EquipmentId}");
            return id;
        });

    public Task UpdateAsync(MaintenanceRecord m, int labId, string oldStatus, string? newCondition, string? newAvailability, int userId) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, """
                UPDATE maintenance_records
                SET maintenance_status = @status, action_taken = @act, result = @res, cost = @cost,
                    completed_at = CASE WHEN @status = 'Completed' THEN COALESCE(completed_at, CURRENT_TIMESTAMP) ELSE NULL END
                WHERE maintenance_id = @id
                """, P("status", m.MaintenanceStatus), P("act", m.ActionTaken), P("res", m.Result), P("cost", m.Cost), P("id", m.MaintenanceId));
            await ChangeEquipmentStatusAsync(conn, tx, m.EquipmentId, labId, newCondition, newAvailability, $"Maintenance #{m.MaintenanceId}", userId);
            await ActivityLogRepository.LogAsync(conn, tx, "MAINTENANCE_UPDATED", "maintenance", m.MaintenanceId, labId, oldStatus, m.MaintenanceStatus,
                $"Progress updated for record #{m.MaintenanceId}");
        });

    // Adds a status row that keeps the current value for whichever property was left unchanged.
    private static async Task ChangeEquipmentStatusAsync(Npgsql.NpgsqlConnection conn, Npgsql.NpgsqlTransaction tx, int equipmentId, int labId,
                                                         string? condition, string? availability, string remarks, int userId)
    {
        if (condition == null && availability == null) return;
        int inserted = await ExecAsync(conn, tx, """
            INSERT INTO equipment_status (equipment_id, physical_condition, availability, remarks, updated_by)
            SELECT cs.equipment_id, COALESCE(@c, cs.physical_condition), COALESCE(@a, cs.availability), @r, @u
            FROM v_current_equipment_status cs WHERE cs.equipment_id = @id
            """, P("c", condition), P("a", availability), P("r", remarks), P("u", userId), P("id", equipmentId));
        if (inserted > 0)
            await ActivityLogRepository.LogAsync(conn, tx, "EQUIPMENT_STATUS_CHANGED", "equipment", equipmentId, labId, null,
                $"{condition ?? "(same)"} / {availability ?? "(same)"}", remarks);
    }
}
