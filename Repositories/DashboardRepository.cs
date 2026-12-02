using System.Data;
using MiniLabMonitoring.Models;
using static MiniLabMonitoring.Data.Sql;

namespace MiniLabMonitoring.Repositories;

public class DashboardStats
{
    public int Laboratories, Equipment, Available, InUse, UnderMaintenance, Damaged, PendingReports, ActiveMaintenance;
}

// [OOP: Structure] REPOSITORY LAYER: the read-only queries behind the dashboard cards and tables.
public class DashboardRepository
{
    private const string LabFilterE = "(@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs))";

    public async Task<DashboardStats> GetStatsAsync(int[]? labs)
    {
        var t = await TableAsync("""
            SELECT (SELECT COUNT(*) FROM laboratories l WHERE (@labs::int[] IS NULL OR l.laboratory_id = ANY(@labs))) AS labs,
                   COUNT(e.equipment_id) AS equip,
                   COUNT(*) FILTER (WHERE cs.availability = 'Available') AS avail,
                   COUNT(*) FILTER (WHERE cs.availability = 'In Use') AS inuse,
                   COUNT(*) FILTER (WHERE cs.availability = 'Under Maintenance') AS undermaint,
                   COUNT(*) FILTER (WHERE cs.physical_condition = 'Damaged') AS damaged,
                   (SELECT COUNT(*) FROM technical_reports r
                    WHERE r.status = 'Pending' AND (@labs::int[] IS NULL OR r.laboratory_id = ANY(@labs))) AS pending,
                   (SELECT COUNT(*) FROM maintenance_records m JOIN equipment me ON me.equipment_id = m.equipment_id
                    WHERE m.maintenance_status = 'In Progress' AND (@labs::int[] IS NULL OR me.laboratory_id = ANY(@labs))) AS activem
            FROM equipment e
            LEFT JOIN v_current_equipment_status cs ON cs.equipment_id = e.equipment_id
            WHERE (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs))
            """, P("labs", labs));
        var r = t.Rows[0];
        return new DashboardStats
        {
            Laboratories = ColInt(r, "labs"), Equipment = ColInt(r, "equip"), Available = ColInt(r, "avail"), InUse = ColInt(r, "inuse"),
            UnderMaintenance = ColInt(r, "undermaint"), Damaged = ColInt(r, "damaged"), PendingReports = ColInt(r, "pending"),
            ActiveMaintenance = ColInt(r, "activem")
        };
    }

    private const string ReportListSelect = """
        SELECT r.report_id AS id, '#' || r.report_id AS "Report", l.laboratory_name AS "Laboratory", e.asset_tag AS "Asset Tag",
               r.issue_title AS "Issue", r.priority AS "Priority", r.status AS "Status",
               to_char(r.submitted_at, 'YYYY-MM-DD HH24:MI') AS "Submitted"
        FROM technical_reports r
        JOIN equipment e ON e.equipment_id = r.equipment_id
        JOIN laboratories l ON l.laboratory_id = r.laboratory_id
        """;

    private const string MaintListSelect = """
        SELECT m.maintenance_id AS id, '#' || m.maintenance_id AS "Record", l.laboratory_name AS "Laboratory", e.asset_tag AS "Asset Tag",
               m.maintenance_type AS "Type", m.maintenance_status AS "Status",
               COALESCE(t.first_name || ' ' || t.last_name, '') AS "Assigned To", to_char(m.started_at, 'YYYY-MM-DD') AS "Started"
        FROM maintenance_records m
        JOIN equipment e ON e.equipment_id = m.equipment_id
        JOIN laboratories l ON l.laboratory_id = e.laboratory_id
        LEFT JOIN users t ON t.user_id = m.technician_id
        """;

    private const string EquipListSelect = """
        SELECT e.equipment_id AS id, l.laboratory_name AS "Laboratory", e.asset_tag AS "Asset Tag", e.equipment_name AS "Equipment",
               cs.physical_condition AS "Condition", cs.availability AS "Availability",
               COALESCE(cs.remarks, '') AS "Remarks"
        FROM equipment e
        JOIN laboratories l ON l.laboratory_id = e.laboratory_id
        JOIN v_current_equipment_status cs ON cs.equipment_id = e.equipment_id
        """;

    public Task<DataTable> GetSectionAsync(DashboardSection section, int[]? labs, int userId) => section switch
    {
        DashboardSection.LabStats => TableAsync("""
            SELECT l.laboratory_name AS "Laboratory", COUNT(e.equipment_id) AS "Equipment",
                   COUNT(*) FILTER (WHERE cs.availability = 'Available') AS "Available",
                   COUNT(*) FILTER (WHERE cs.availability = 'In Use') AS "In Use",
                   COUNT(*) FILTER (WHERE cs.availability = 'Under Maintenance') AS "Under Maintenance",
                   COUNT(*) FILTER (WHERE cs.physical_condition = 'Damaged') AS "Damaged",
                   (SELECT COUNT(*) FROM technical_reports r WHERE r.laboratory_id = l.laboratory_id AND r.status = 'Pending') AS "Pending Reports"
            FROM laboratories l
            LEFT JOIN equipment e ON e.laboratory_id = l.laboratory_id
            LEFT JOIN v_current_equipment_status cs ON cs.equipment_id = e.equipment_id
            WHERE (@labs::int[] IS NULL OR l.laboratory_id = ANY(@labs))
            GROUP BY l.laboratory_id, l.laboratory_name
            ORDER BY l.laboratory_id
            """, P("labs", labs)),

        DashboardSection.PendingReports => TableAsync(ReportListSelect + """

            WHERE r.status = 'Pending' AND (@labs::int[] IS NULL OR r.laboratory_id = ANY(@labs))
            ORDER BY CASE r.priority WHEN 'Critical' THEN 1 WHEN 'High' THEN 2 WHEN 'Medium' THEN 3 ELSE 4 END, r.submitted_at
            LIMIT 10
            """, P("labs", labs)),

        DashboardSection.RecentMaintenance => TableAsync(MaintListSelect + """

            WHERE (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs))
            ORDER BY m.started_at DESC LIMIT 10
            """, P("labs", labs)),

        DashboardSection.RecentActivity => TableAsync("""
            SELECT to_char(a.logged_at, 'YYYY-MM-DD HH24:MI') AS "When", COALESCE(u.username, '(none)') AS "User",
                   a.action AS "Action", COALESCE(a.details, '') AS "Details"
            FROM activity_logs a LEFT JOIN users u ON u.user_id = a.user_id
            ORDER BY a.logged_at DESC, a.log_id DESC LIMIT 10
            """),

        DashboardSection.AssignedReports => TableAsync(ReportListSelect + """

            WHERE r.assigned_technician_id = @uid AND r.status IN ('Pending', 'Reviewing', 'In Progress')
              AND (@labs::int[] IS NULL OR r.laboratory_id = ANY(@labs))
            ORDER BY r.submitted_at
            """, P("labs", labs), P("uid", userId)),

        DashboardSection.MyMaintenance => TableAsync(MaintListSelect + """

            WHERE m.technician_id = @uid AND m.maintenance_status IN ('Scheduled', 'In Progress')
              AND (@labs::int[] IS NULL OR e.laboratory_id = ANY(@labs))
            ORDER BY m.started_at DESC
            """, P("labs", labs), P("uid", userId)),

        DashboardSection.UnderMaintenance => TableAsync(EquipListSelect + $"""

            WHERE cs.availability = 'Under Maintenance' AND {LabFilterE}
            ORDER BY l.laboratory_name, e.asset_tag
            """, P("labs", labs)),

        DashboardSection.NeedsAttention => TableAsync(EquipListSelect + $"""

            WHERE (cs.physical_condition IN ('Poor', 'Damaged') OR cs.availability = 'Unavailable') AND {LabFilterE}
            ORDER BY l.laboratory_name, e.asset_tag
            """, P("labs", labs)),

        DashboardSection.MySubmittedReports => TableAsync(ReportListSelect + """

            WHERE r.reported_by = @uid
            ORDER BY r.submitted_at DESC LIMIT 10
            """, P("uid", userId)),

        DashboardSection.TodaySchedules => TableAsync("""
            SELECT s.schedule_id AS id, l.laboratory_name AS "Laboratory", sec.section_name AS "Section", sub.subject_code AS "Subject",
                   p.professor_name AS "Professor", to_char(s.start_time, 'FMHH12:MI AM') AS "Start", to_char(s.end_time, 'FMHH12:MI AM') AS "End"
            FROM laboratory_schedules s
            JOIN laboratories l ON l.laboratory_id = s.laboratory_id
            JOIN sections sec ON sec.section_id = s.section_id
            JOIN subjects sub ON sub.subject_id = s.subject_id
            JOIN professors p ON p.professor_id = s.professor_id
            WHERE s.day_of_week = @day AND (@labs::int[] IS NULL OR s.laboratory_id = ANY(@labs))
            ORDER BY l.laboratory_name, s.start_time
            """, P("labs", labs), P("day", DateTime.Now.DayOfWeek.ToString())),

        DashboardSection.ConditionSummary => TableAsync($"""
            SELECT cs.physical_condition AS "Condition", COUNT(*) AS "Equipment"
            FROM equipment e JOIN v_current_equipment_status cs ON cs.equipment_id = e.equipment_id
            WHERE {LabFilterE}
            GROUP BY cs.physical_condition
            ORDER BY CASE cs.physical_condition WHEN 'Excellent' THEN 1 WHEN 'Good' THEN 2 WHEN 'Fair' THEN 3 WHEN 'Poor' THEN 4 ELSE 5 END
            """, P("labs", labs)),

        _ => throw new ArgumentOutOfRangeException(nameof(section))
    };
}
