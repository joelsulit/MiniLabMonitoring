using System.Data;
using static MiniLabMonitoring.Data.Sql;

namespace MiniLabMonitoring.Repositories;

public enum ReportType
{
    EquipmentInventory, LaboratorySummary, EquipmentCondition, EquipmentAvailability,
    TechnicalIssues, MaintenanceHistory, LaboratorySchedule
}

// [OOP: Structure] REPOSITORY LAYER: the SQL behind the 7 reports. No rules, only queries.
/// <summary>The SQL behind the seven printable/exportable reports.</summary>
public class ReportingRepository
{
    private const string EquipBase = """
        FROM equipment e
        JOIN equipment_categories c ON c.category_id = e.category_id
        JOIN laboratories l ON l.laboratory_id = e.laboratory_id
        LEFT JOIN v_current_equipment_status cs ON cs.equipment_id = e.equipment_id
        """;

    public Task<DataTable> GenerateAsync(ReportType type, int? labId, string? status, DateOnly? fromDate, DateOnly? to, int[]? labIds)
    {
        var common = new[] { P("labs", labIds), P("lab", labId) };
        var withStatus = new[] { P("labs", labIds), P("lab", labId), P("status", status), P("from", fromDate), P("to", to) };

        return type switch
        {
            ReportType.EquipmentInventory => TableAsync("""
                SELECT e.asset_tag AS "Asset Tag", e.equipment_name AS "Equipment", c.category_name AS "Category",
                       COALESCE(e.brand, '') AS "Brand", COALESCE(e.model, '') AS "Model", COALESCE(e.serial_number, '') AS "Serial Number",
                       l.laboratory_name AS "Laboratory", COALESCE(cs.physical_condition, '') AS "Condition",
                       COALESCE(cs.availability, '') AS "Availability", COALESCE(to_char(e.acquisition_date, 'YYYY-MM-DD'), '') AS "Acquired",
                       e.purchase_cost AS "Cost", to_char(e.registered_at, 'YYYY-MM-DD') AS "Registered"
                """ + "\n" + EquipBase + """

                WHERE (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs)) AND (@lab::int IS NULL OR e.laboratory_id = @lab)
                  AND (@status::text IS NULL OR cs.availability = @status)
                  AND (@from::date IS NULL OR e.registered_at >= @from::date) AND (@to::date IS NULL OR e.registered_at < @to::date + 1)
                ORDER BY l.laboratory_name, e.asset_tag
                """, withStatus),

            ReportType.LaboratorySummary => TableAsync("""
                SELECT l.laboratory_name AS "Laboratory", COUNT(e.equipment_id) AS "Total Equipment",
                       COUNT(*) FILTER (WHERE cs.availability = 'Available') AS "Available",
                       COUNT(*) FILTER (WHERE cs.availability = 'In Use') AS "In Use",
                       COUNT(*) FILTER (WHERE cs.availability = 'Under Maintenance') AS "Under Maintenance",
                       COUNT(*) FILTER (WHERE cs.availability = 'Unavailable') AS "Unavailable",
                       COUNT(*) FILTER (WHERE cs.physical_condition IN ('Poor', 'Damaged')) AS "Poor or Damaged",
                       COALESCE(SUM(e.purchase_cost), 0) AS "Total Cost"
                FROM laboratories l
                LEFT JOIN equipment e ON e.laboratory_id = l.laboratory_id
                LEFT JOIN v_current_equipment_status cs ON cs.equipment_id = e.equipment_id
                WHERE (@labs::int[] IS NULL OR l.laboratory_id = ANY(@labs)) AND (@lab::int IS NULL OR l.laboratory_id = @lab)
                GROUP BY l.laboratory_id, l.laboratory_name ORDER BY l.laboratory_id
                """, common),

            ReportType.EquipmentCondition => TableAsync("""
                SELECT l.laboratory_name AS "Laboratory", e.asset_tag AS "Asset Tag", e.equipment_name AS "Equipment",
                       c.category_name AS "Category", COALESCE(cs.physical_condition, '') AS "Condition",
                       COALESCE(cs.availability, '') AS "Availability", COALESCE(cs.remarks, '') AS "Remarks",
                       COALESCE(to_char(cs.updated_at, 'YYYY-MM-DD HH24:MI'), '') AS "Last Updated"
                """ + "\n" + EquipBase + """

                WHERE (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs)) AND (@lab::int IS NULL OR e.laboratory_id = @lab)
                  AND (@status::text IS NULL OR cs.physical_condition = @status)
                  AND (@from::date IS NULL OR cs.updated_at >= @from::date) AND (@to::date IS NULL OR cs.updated_at < @to::date + 1)
                ORDER BY l.laboratory_name, CASE cs.physical_condition WHEN 'Damaged' THEN 1 WHEN 'Poor' THEN 2 WHEN 'Fair' THEN 3 WHEN 'Good' THEN 4 ELSE 5 END, e.asset_tag
                """, withStatus),

            ReportType.EquipmentAvailability => TableAsync("""
                SELECT l.laboratory_name AS "Laboratory", e.asset_tag AS "Asset Tag", e.equipment_name AS "Equipment",
                       c.category_name AS "Category", COALESCE(cs.availability, '') AS "Availability",
                       COALESCE(cs.physical_condition, '') AS "Condition", COALESCE(cs.remarks, '') AS "Remarks",
                       COALESCE(to_char(cs.updated_at, 'YYYY-MM-DD HH24:MI'), '') AS "Last Updated"
                """ + "\n" + EquipBase + """

                WHERE (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs)) AND (@lab::int IS NULL OR e.laboratory_id = @lab)
                  AND (@status::text IS NULL OR cs.availability = @status)
                  AND (@from::date IS NULL OR cs.updated_at >= @from::date) AND (@to::date IS NULL OR cs.updated_at < @to::date + 1)
                ORDER BY l.laboratory_name, cs.availability, e.asset_tag
                """, withStatus),

            ReportType.TechnicalIssues => TableAsync("""
                SELECT '#' || r.report_id AS "Report", l.laboratory_name AS "Laboratory", e.asset_tag AS "Asset Tag",
                       e.equipment_name AS "Equipment", r.issue_title AS "Issue", r.priority AS "Priority", r.status AS "Status",
                       ru.first_name || ' ' || ru.last_name AS "Reported By",
                       COALESCE(t.first_name || ' ' || t.last_name, '(unassigned)') AS "Assigned To",
                       to_char(r.submitted_at, 'YYYY-MM-DD HH24:MI') AS "Submitted",
                       COALESCE(to_char(r.resolved_at, 'YYYY-MM-DD HH24:MI'), '') AS "Resolved"
                FROM technical_reports r
                JOIN equipment e ON e.equipment_id = r.equipment_id
                JOIN laboratories l ON l.laboratory_id = r.laboratory_id
                JOIN users ru ON ru.user_id = r.reported_by
                LEFT JOIN users t ON t.user_id = r.assigned_technician_id
                WHERE (@labs::int[] IS NULL OR r.laboratory_id = ANY(@labs)) AND (@lab::int IS NULL OR r.laboratory_id = @lab)
                  AND (@status::text IS NULL OR r.status = @status)
                  AND (@from::date IS NULL OR r.submitted_at >= @from::date) AND (@to::date IS NULL OR r.submitted_at < @to::date + 1)
                ORDER BY r.submitted_at DESC
                """, withStatus),

            ReportType.MaintenanceHistory => TableAsync("""
                SELECT '#' || m.maintenance_id AS "Record", l.laboratory_name AS "Laboratory", e.asset_tag AS "Asset Tag",
                       e.equipment_name AS "Equipment", m.maintenance_type AS "Type", m.maintenance_status AS "Status",
                       COALESCE(t.first_name || ' ' || t.last_name, '') AS "Assigned To", COALESCE('#' || m.report_id, '') AS "Report",
                       m.description AS "Description", COALESCE(m.action_taken, '') AS "Action Taken", COALESCE(m.result, '') AS "Result",
                       m.cost AS "Cost", to_char(m.started_at, 'YYYY-MM-DD') AS "Started",
                       COALESCE(to_char(m.completed_at, 'YYYY-MM-DD'), '') AS "Completed"
                FROM maintenance_records m
                JOIN equipment e ON e.equipment_id = m.equipment_id
                JOIN laboratories l ON l.laboratory_id = e.laboratory_id
                LEFT JOIN users t ON t.user_id = m.technician_id
                WHERE (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs)) AND (@lab::int IS NULL OR e.laboratory_id = @lab)
                  AND (@status::text IS NULL OR m.maintenance_status = @status)
                  AND (@from::date IS NULL OR m.started_at >= @from::date) AND (@to::date IS NULL OR m.started_at < @to::date + 1)
                ORDER BY m.started_at DESC
                """, withStatus),

            ReportType.LaboratorySchedule => TableAsync("""
                SELECT l.laboratory_name AS "Laboratory", s.day_of_week AS "Day",
                       to_char(s.start_time, 'FMHH12:MI AM') AS "Start", to_char(s.end_time, 'FMHH12:MI AM') AS "End",
                       sec.section_name AS "Section", sub.subject_code AS "Subject", p.professor_name AS "Professor"
                FROM laboratory_schedules s
                JOIN laboratories l ON l.laboratory_id = s.laboratory_id
                JOIN sections sec ON sec.section_id = s.section_id
                JOIN subjects sub ON sub.subject_id = s.subject_id
                JOIN professors p ON p.professor_id = s.professor_id
                WHERE (@labs::int[] IS NULL OR s.laboratory_id = ANY(@labs)) AND (@lab::int IS NULL OR s.laboratory_id = @lab)
                  AND (@status::text IS NULL OR s.day_of_week = @status)
                ORDER BY s.laboratory_id,
                         CASE s.day_of_week WHEN 'Monday' THEN 1 WHEN 'Tuesday' THEN 2 WHEN 'Wednesday' THEN 3 WHEN 'Thursday' THEN 4
                                            WHEN 'Friday' THEN 5 WHEN 'Saturday' THEN 6 ELSE 7 END, s.start_time
                """, new[] { P("labs", labIds), P("lab", labId), P("status", status) }),

            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }
}
