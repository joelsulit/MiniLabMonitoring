using System.Data;
using MiniLabMonitoring.Data;
using MiniLabMonitoring.Models;
using static MiniLabMonitoring.Data.Sql;

namespace MiniLabMonitoring.Repositories;

// [OOP: Structure] REPOSITORY LAYER: all SQL for technical reports. It rebuilds TechnicalReport objects with the
// 'loaded from database' constructor and saves changes inside transactions.
public class ReportRepository
{
    public Task<DataTable> SearchAsync(string? q, string? status, string? priority, int? labId, int? equipmentId, int? ownerId, int[]? labIds) =>
        TableAsync("""
            SELECT r.report_id AS id, '#' || r.report_id AS "Report", l.laboratory_name AS "Laboratory",
                   e.asset_tag AS "Asset Tag", e.equipment_name AS "Equipment", r.issue_title AS "Issue",
                   r.priority AS "Priority", r.status AS "Status",
                   COALESCE(t.first_name || ' ' || t.last_name, '(unassigned)') AS "Assigned To",
                   ru.first_name || ' ' || ru.last_name AS "Reported By",
                   to_char(r.submitted_at, 'YYYY-MM-DD HH24:MI') AS "Submitted"
            FROM technical_reports r
            JOIN equipment e ON e.equipment_id = r.equipment_id
            JOIN laboratories l ON l.laboratory_id = r.laboratory_id
            JOIN users ru ON ru.user_id = r.reported_by
            LEFT JOIN users t ON t.user_id = r.assigned_technician_id
            WHERE (@labs::int[] IS NULL OR r.laboratory_id = ANY(@labs))
              AND (@lab::int IS NULL OR r.laboratory_id = @lab)
              AND (@status::text IS NULL OR r.status = @status)
              AND (@prio::text IS NULL OR r.priority = @prio)
              AND (@eq::int IS NULL OR r.equipment_id = @eq)
              AND (@own::int IS NULL OR r.reported_by = @own)
              AND (@q::text IS NULL OR r.issue_title ILIKE @q OR e.asset_tag ILIKE @q OR e.equipment_name ILIKE @q)
            ORDER BY CASE r.status WHEN 'Pending' THEN 1 WHEN 'Reviewing' THEN 2 WHEN 'In Progress' THEN 3 ELSE 4 END,
                     CASE r.priority WHEN 'Critical' THEN 1 WHEN 'High' THEN 2 WHEN 'Medium' THEN 3 ELSE 4 END,
                     r.submitted_at DESC
            """, P("labs", labIds), P("lab", labId), P("status", status), P("prio", priority), P("eq", equipmentId), P("own", ownerId), P("q", q));

    public Task<DataTable> GetDetailAsync(int id) =>
        TableAsync("""
            SELECT r.report_id AS id, '#' || r.report_id AS "Report", l.laboratory_name AS "Laboratory",
                   e.asset_tag || ' - ' || e.equipment_name AS "Equipment", r.priority AS "Priority", r.status AS "Status",
                   ru.first_name || ' ' || ru.last_name AS "Reported By",
                   COALESCE(t.first_name || ' ' || t.last_name, '(unassigned)') AS "Assigned To",
                   to_char(r.submitted_at, 'YYYY-MM-DD HH24:MI') AS "Submitted",
                   COALESCE(to_char(r.resolved_at, 'YYYY-MM-DD HH24:MI'), '') AS "Resolved",
                   r.issue_title AS "Issue", r.issue_description AS "Description",
                   COALESCE(r.resolution_notes, '') AS "Resolution Notes"
            FROM technical_reports r
            JOIN equipment e ON e.equipment_id = r.equipment_id
            JOIN laboratories l ON l.laboratory_id = r.laboratory_id
            JOIN users ru ON ru.user_id = r.reported_by
            LEFT JOIN users t ON t.user_id = r.assigned_technician_id
            WHERE r.report_id = @id
            """, P("id", id));

    public async Task<TechnicalReport?> GetByIdAsync(int id)
    {
        var t = await TableAsync("""
            SELECT report_id, equipment_id, laboratory_id, reported_by, assigned_technician_id, issue_title, issue_description,
                   priority, status, submitted_at, resolved_at, resolution_notes
            FROM technical_reports WHERE report_id = @id
            """, P("id", id));
        if (t.Rows.Count == 0) return null;
        var r = t.Rows[0];
        return new TechnicalReport(
            ColInt(r, "report_id"), ColInt(r, "equipment_id"), ColInt(r, "laboratory_id"), ColInt(r, "reported_by"),
            ColNInt(r, "assigned_technician_id"), ColStr(r, "issue_title")!, ColStr(r, "issue_description")!,
            ColStr(r, "priority")!, ColStr(r, "status")!, ColStamp(r, "submitted_at") ?? DateTime.Now,
            ColStamp(r, "resolved_at"), ColStr(r, "resolution_notes"));
    }

    /// <summary>The laboratory is taken from the equipment row itself, never from what the screen sends.</summary>
    public Task<int> InsertAsync(TechnicalReport r) =>
        DatabaseConnection.InTransactionAsync(async (conn, tx) =>
        {
            int id = await ScalarAsync<int>(conn, tx, """
                INSERT INTO technical_reports (equipment_id, laboratory_id, reported_by, issue_title, issue_description, priority)
                SELECT e.equipment_id, e.laboratory_id, @by, @title, @desc, @prio FROM equipment e WHERE e.equipment_id = @eq
                RETURNING report_id
                """, P("by", r.ReportedBy), P("title", r.IssueTitle), P("desc", r.IssueDescription), P("prio", r.Priority), P("eq", r.EquipmentId));
            if (id == 0) throw new Helpers.BusinessRuleException("The selected equipment no longer exists.");
            await ActivityLogRepository.LogAsync(conn, tx, "REPORT_SUBMITTED", "technical_report", id, r.LaboratoryId, null, "Pending",
                $"{r.Priority}: {r.IssueTitle}");
            return id;
        });

    public Task AssignTechnicianAsync(int reportId, int labId, int technicianId, string technicianName) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, "UPDATE technical_reports SET assigned_technician_id = @t, updated_at = CURRENT_TIMESTAMP WHERE report_id = @id",
                P("t", technicianId), P("id", reportId));
            await ActivityLogRepository.LogAsync(conn, tx, "REPORT_ASSIGNED", "technical_report", reportId, labId, null, technicianName,
                $"Assigned to {technicianName}");
        });

    public Task ChangeStatusAsync(int reportId, int labId, string oldStatus, string newStatus, string? notes) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, """
                UPDATE technical_reports
                SET status = @s, updated_at = CURRENT_TIMESTAMP,
                    resolved_at = CASE WHEN @s = 'Resolved' THEN CURRENT_TIMESTAMP ELSE resolved_at END,
                    resolution_notes = COALESCE(@n, resolution_notes)
                WHERE report_id = @id
                """, P("s", newStatus), P("n", notes), P("id", reportId));
            await ActivityLogRepository.LogAsync(conn, tx, "REPORT_STATUS_CHANGED", "technical_report", reportId, labId, oldStatus, newStatus, notes);
        });

    public Task AddAttachmentAsync(int reportId, string fileName, string filePath, string? contentType, int userId) =>
        ExecAsync("""
            INSERT INTO report_attachments (report_id, file_name, file_path, content_type, uploaded_by)
            VALUES (@r, @n, @p, @c, @u)
            """, P("r", reportId), P("n", fileName), P("p", filePath), P("c", contentType), P("u", userId));

    public Task<DataTable> GetAttachmentsAsync(int reportId) =>
        TableAsync("""
            SELECT attachment_id AS id, file_name AS "File", to_char(uploaded_at, 'YYYY-MM-DD HH24:MI') AS "Uploaded"
            FROM report_attachments WHERE report_id = @id ORDER BY uploaded_at
            """, P("id", reportId));

    public Task<string?> GetAttachmentPathAsync(int attachmentId) =>
        ScalarAsync<string>("SELECT file_path FROM report_attachments WHERE attachment_id = @id", P("id", attachmentId));

    public Task<List<LookupItem>> GetOpenReportLookupAsync(int[]? labIds) =>
        LookupAsync("""
            SELECT r.report_id, '#' || r.report_id || ' - ' || r.issue_title || ' (' || e.asset_tag || ')'
            FROM technical_reports r JOIN equipment e ON e.equipment_id = r.equipment_id
            WHERE r.status IN ('Pending', 'Reviewing', 'In Progress') AND (@labs::int[] IS NULL OR r.laboratory_id = ANY(@labs))
            ORDER BY r.report_id DESC
            """, P("labs", labIds));
}
