using System.Data;
using Npgsql;
using MiniLabMonitoring.Data;
using MiniLabMonitoring.Models;
using static MiniLabMonitoring.Data.Sql;

namespace MiniLabMonitoring.Repositories;

// [OOP: Structure] REPOSITORY LAYER: all SQL for laboratory schedules. It returns model objects (LaboratorySchedule);
// the overlap RULE is NOT here, it is in LaboratorySchedule.OverlapsWith.
public class ScheduleRepository
{
    // "Review" column: overlaps are computed live with the spec's rule; "Check entry" marks an odd subject code.
    private const string ReviewCase = """
        CASE
          WHEN EXISTS (SELECT 1 FROM laboratory_schedules o
                       WHERE o.schedule_id <> s.schedule_id AND o.laboratory_id = s.laboratory_id AND o.day_of_week = s.day_of_week
                         AND s.start_time < o.end_time AND s.end_time > o.start_time)
            THEN CASE WHEN EXISTS (SELECT 1 FROM schedule_review_flags f
                                   WHERE f.schedule_id = s.schedule_id AND f.flag_type = 'Time Overlap' AND f.is_resolved)
                      THEN 'Overlap (reviewed)' ELSE 'Overlap' END
          WHEN sub.subject_code = p.professor_name OR sub.subject_code LIKE '%,%'
            THEN CASE WHEN EXISTS (SELECT 1 FROM schedule_review_flags f
                                   WHERE f.schedule_id = s.schedule_id AND f.flag_type = 'Questionable Entry' AND f.is_resolved)
                      THEN 'Check entry (reviewed)' ELSE 'Check entry' END
          ELSE '' END
        """;

    private const string DayOrder = """
        CASE s.day_of_week WHEN 'Monday' THEN 1 WHEN 'Tuesday' THEN 2 WHEN 'Wednesday' THEN 3 WHEN 'Thursday' THEN 4
                           WHEN 'Friday' THEN 5 WHEN 'Saturday' THEN 6 ELSE 7 END
        """;

    public Task<DataTable> SearchAsync(int? labId, string? day, string? section, string? subject, string? professor,
                                       string? nowDay, TimeOnly? nowTime, int[]? labIds) =>
        TableAsync($"""
            SELECT s.schedule_id AS id, l.laboratory_name AS "Laboratory", s.day_of_week AS "Day",
                   to_char(s.start_time, 'FMHH12:MI AM') AS "Start", to_char(s.end_time, 'FMHH12:MI AM') AS "End",
                   sec.section_name AS "Section", sub.subject_code AS "Subject", p.professor_name AS "Professor",
                   {ReviewCase} AS "Review"
            FROM laboratory_schedules s
            JOIN laboratories l ON l.laboratory_id = s.laboratory_id
            JOIN sections sec ON sec.section_id = s.section_id
            JOIN subjects sub ON sub.subject_id = s.subject_id
            JOIN professors p ON p.professor_id = s.professor_id
            WHERE (@labs::int[] IS NULL OR s.laboratory_id = ANY(@labs))
              AND (@lab::int IS NULL OR s.laboratory_id = @lab)
              AND (@day::text IS NULL OR s.day_of_week = @day)
              AND (@sec::text IS NULL OR sec.section_name ILIKE @sec)
              AND (@sub::text IS NULL OR sub.subject_code ILIKE @sub)
              AND (@prof::text IS NULL OR p.professor_name ILIKE @prof)
              AND (@nowDay::text IS NULL OR (s.day_of_week = @nowDay AND s.start_time <= @nowTime::time AND s.end_time > @nowTime::time))
            ORDER BY s.laboratory_id, {DayOrder}, s.start_time
            """, P("labs", labIds), P("lab", labId), P("day", day), P("sec", section), P("sub", subject), P("prof", professor),
            P("nowDay", nowDay), P("nowTime", nowTime));

    private const string ScheduleSelect = """
        SELECT s.schedule_id, s.laboratory_id, s.day_of_week, s.start_time, s.end_time,
               sec.section_name, sub.subject_code, p.professor_name
        FROM laboratory_schedules s
        JOIN sections sec ON sec.section_id = s.section_id
        JOIN subjects sub ON sub.subject_id = s.subject_id
        JOIN professors p ON p.professor_id = s.professor_id
        """;

    private static LaboratorySchedule MapSchedule(DataRow r) => new()
    {
        ScheduleId = ColInt(r, "schedule_id"), LaboratoryId = ColInt(r, "laboratory_id"), DayOfWeek = ColStr(r, "day_of_week")!,
        StartTime = ColTime(r, "start_time"), EndTime = ColTime(r, "end_time"),
        SectionName = ColStr(r, "section_name")!, SubjectCode = ColStr(r, "subject_code")!, ProfessorName = ColStr(r, "professor_name")!
    };

    /// <summary>All schedules of one laboratory on one day. The overlap rule itself is applied in C# (LaboratorySchedule.OverlapsWith).</summary>
    public async Task<List<LaboratorySchedule>> GetSameDayAsync(int labId, string day, int? excludeId)
    {
        var t = await TableAsync(ScheduleSelect + """

            WHERE s.laboratory_id = @lab AND s.day_of_week = @day AND (@ex::int IS NULL OR s.schedule_id <> @ex)
            ORDER BY s.start_time
            """, P("lab", labId), P("day", day), P("ex", excludeId));
        return t.Rows.Cast<DataRow>().Select(MapSchedule).ToList();
    }

    public async Task<LaboratorySchedule?> GetByIdAsync(int id)
    {
        var t = await TableAsync(ScheduleSelect + " WHERE s.schedule_id = @id", P("id", id));
        return t.Rows.Count == 0 ? null : MapSchedule(t.Rows[0]);
    }

    // Finds (or creates) the section / subject / professor rows, returning their ids.
    private static async Task<(int Section, int Subject, int Professor)> ResolveIdsAsync(NpgsqlConnection conn, NpgsqlTransaction tx, LaboratorySchedule s)
    {
        var sec = Section.Parse(s.SectionName);
        int sectionId = await ScalarAsync<int>(conn, tx, """
            INSERT INTO sections (section_name, course, year_level) VALUES (@n, @c, @y)
            ON CONFLICT (section_name) DO UPDATE SET section_name = EXCLUDED.section_name RETURNING section_id
            """, P("n", sec.SectionName), P("c", sec.Course), P("y", sec.YearLevel));
        int subjectId = await ScalarAsync<int>(conn, tx, """
            INSERT INTO subjects (subject_code) VALUES (@c)
            ON CONFLICT (subject_code) DO UPDATE SET subject_code = EXCLUDED.subject_code RETURNING subject_id
            """, P("c", s.SubjectCode));
        int professorId = await ScalarAsync<int>(conn, tx, """
            INSERT INTO professors (professor_name) VALUES (@n)
            ON CONFLICT (professor_name) DO UPDATE SET professor_name = EXCLUDED.professor_name RETURNING professor_id
            """, P("n", s.ProfessorName));
        return (sectionId, subjectId, professorId);
    }

    private static string Describe(LaboratorySchedule s) =>
        $"{s.DayOfWeek} {s.SectionName} {s.SubjectCode} {s.StartTime:HH:mm}-{s.EndTime:HH:mm}";

    public Task<int> InsertAsync(LaboratorySchedule s) =>
        DatabaseConnection.InTransactionAsync(async (conn, tx) =>
        {
            var ids = await ResolveIdsAsync(conn, tx, s);
            int id = await ScalarAsync<int>(conn, tx, """
                INSERT INTO laboratory_schedules (laboratory_id, section_id, subject_id, professor_id, day_of_week, start_time, end_time)
                VALUES (@lab, @sec, @sub, @prof, @day, @start, @end) RETURNING schedule_id
                """, P("lab", s.LaboratoryId), P("sec", ids.Section), P("sub", ids.Subject), P("prof", ids.Professor),
                P("day", s.DayOfWeek), P("start", s.StartTime), P("end", s.EndTime));
            await ActivityLogRepository.LogAsync(conn, tx, "SCHEDULE_CREATED", "schedule", id, s.LaboratoryId, null, null, Describe(s));
            return id;
        });

    public Task UpdateAsync(LaboratorySchedule s) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            var ids = await ResolveIdsAsync(conn, tx, s);
            await ExecAsync(conn, tx, """
                UPDATE laboratory_schedules SET laboratory_id = @lab, section_id = @sec, subject_id = @sub, professor_id = @prof,
                       day_of_week = @day, start_time = @start, end_time = @end
                WHERE schedule_id = @id
                """, P("lab", s.LaboratoryId), P("sec", ids.Section), P("sub", ids.Subject), P("prof", ids.Professor),
                P("day", s.DayOfWeek), P("start", s.StartTime), P("end", s.EndTime), P("id", s.ScheduleId));
            await ActivityLogRepository.LogAsync(conn, tx, "SCHEDULE_UPDATED", "schedule", s.ScheduleId, s.LaboratoryId, null, null, Describe(s));
        });

    public Task DeleteAsync(LaboratorySchedule s) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            await ExecAsync(conn, tx, "DELETE FROM laboratory_schedules WHERE schedule_id = @id", P("id", s.ScheduleId));
            await ActivityLogRepository.LogAsync(conn, tx, "SCHEDULE_DELETED", "schedule", s.ScheduleId, s.LaboratoryId, null, null, Describe(s));
        });

    /// <summary>Administrator acknowledges an overlap / questionable entry. The schedule itself is NOT changed.</summary>
    public Task MarkReviewedAsync(int scheduleId, int labId, int userId) =>
        DatabaseConnection.RunInTransactionAsync(async (conn, tx) =>
        {
            int updated = await ExecAsync(conn, tx, """
                UPDATE schedule_review_flags SET is_resolved = TRUE, resolved_by = @u, resolved_at = CURRENT_TIMESTAMP
                WHERE schedule_id = @id AND NOT is_resolved
                """, P("u", userId), P("id", scheduleId));
            if (updated == 0)
            {
                // flag created at review time (for rows added through the application)
                await ExecAsync(conn, tx, """
                    INSERT INTO schedule_review_flags (schedule_id, flag_type, note, is_resolved, resolved_by, resolved_at)
                    SELECT s.schedule_id, 'Time Overlap', 'Reviewed by administrator', TRUE, @u, CURRENT_TIMESTAMP
                    FROM laboratory_schedules s
                    WHERE s.schedule_id = @id AND EXISTS (
                        SELECT 1 FROM laboratory_schedules o
                        WHERE o.schedule_id <> s.schedule_id AND o.laboratory_id = s.laboratory_id AND o.day_of_week = s.day_of_week
                          AND s.start_time < o.end_time AND s.end_time > o.start_time)
                    ON CONFLICT DO NOTHING
                    """, P("u", userId), P("id", scheduleId));
                await ExecAsync(conn, tx, """
                    INSERT INTO schedule_review_flags (schedule_id, flag_type, note, is_resolved, resolved_by, resolved_at)
                    SELECT s.schedule_id, 'Questionable Entry', 'Reviewed by administrator', TRUE, @u, CURRENT_TIMESTAMP
                    FROM laboratory_schedules s
                    JOIN subjects sub ON sub.subject_id = s.subject_id
                    JOIN professors p ON p.professor_id = s.professor_id
                    WHERE s.schedule_id = @id AND (sub.subject_code = p.professor_name OR sub.subject_code LIKE '%,%')
                    ON CONFLICT DO NOTHING
                    """, P("u", userId), P("id", scheduleId));
            }
            await ActivityLogRepository.LogAsync(conn, tx, "SCHEDULE_REVIEWED", "schedule", scheduleId, labId, details: "Administrator marked the schedule as reviewed");
        });

    public Task<List<string>> GetSectionNamesAsync() => StringsAsync("SELECT section_name FROM sections ORDER BY section_name");
    public Task<List<string>> GetSubjectCodesAsync() => StringsAsync("SELECT subject_code FROM subjects ORDER BY subject_code");
    public Task<List<string>> GetProfessorNamesAsync() => StringsAsync("SELECT professor_name FROM professors ORDER BY professor_name");
}
