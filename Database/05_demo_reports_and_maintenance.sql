-- =====================================================================
-- 05_demo_reports_and_maintenance.sql: DEMO DATA so every screen has something to show
-- Run AFTER 04_equipment_seed.sql. Everything here is sample data (people, costs and dates are placeholders).
-- It contains: laboratory access for the three demo accounts, 15 technical reports in every state,
-- 8 maintenance records and the matching history. For real use, do not run it (or delete the rows).
-- =====================================================================

BEGIN;

-- DEMO ONLY: the three confirmed non-admin accounts get access to all four laboratories, so you can sign in as each
-- role and see data. To undo:  DELETE FROM user_laboratories WHERE user_id IN
--   (SELECT user_id FROM users WHERE username IN ('shaznay.ojeda','john.longalong','rodel.laguna'));
INSERT INTO user_laboratories (user_id, laboratory_id)
SELECT u.user_id, l.laboratory_id
FROM users u CROSS JOIN laboratories l
WHERE u.username IN ('shaznay.ojeda', 'john.longalong', 'rodel.laguna')
ON CONFLICT DO NOTHING;

CREATE TEMP TABLE demo_reports (
    tag text, title text, descr text, priority text, status text, assigned boolean, days_ago int, notes text
) ON COMMIT DROP;

INSERT INTO demo_reports VALUES
 ('CL-201-007', 'No display on startup', 'The computer turns on but the monitor shows no signal. A different monitor cable was tried.', 'High', 'Pending', false, 6, NULL),
 ('CL-201-014', 'Very slow and freezes often', 'Freezes when more than two programs are open, even a web browser. The unit has only 4 GB of RAM.', 'Low', 'Pending', false, 12, NULL),
 ('CL-201-021', 'Power supply failure', 'The unit turned off with a clicking sound and will not turn on again.', 'High', 'In Progress', true, 9, NULL),
 ('CL-201-028', 'USB ports not working', 'The keyboard and mouse are not detected on any USB port.', 'Medium', 'In Progress', true, 3, NULL),
 ('CL-202-003', 'Computer does not power on', 'No lights and no fan. The power cable and the outlet were tested and are fine.', 'Critical', 'Pending', false, 2, NULL),
 ('CL-202-011', 'Network keeps disconnecting', 'Loses the connection every few minutes. Other computers on the same switch are fine.', 'Medium', 'Reviewing', true, 8, NULL),
 ('CL-202-019', 'Overheating and shutting down', 'The case is hot and the computer turns off after about 15 minutes of use.', 'High', 'In Progress', true, 7, NULL),
 ('CL-202-030', 'Keyboard and mouse not responding', 'Neither the keyboard nor the mouse reacts, even after unplugging and replugging.', 'Low', 'Resolved', true, 30, 'Installed a new keyboard and mouse. Tested for 30 minutes without problems.'),
 ('CL-203-012', 'Windows will not start', 'Stuck on the repair screen after the Windows logo appears.', 'High', 'Pending', false, 5, NULL),
 ('CL-203-027', 'Windows updates keep failing', 'The update fails again and again, and the computer restarts by itself during class.', 'Medium', 'Reviewing', true, 11, NULL),
 ('CL-203-033', 'Burning smell from the unit', 'A burning smell came from the case and the computer turned off. The unit was unplugged immediately.', 'Critical', 'Reviewing', true, 1, NULL),
 ('CL-204-005', 'Random shutdowns', 'The computer turns off without warning, usually after about 20 minutes.', 'Medium', 'Pending', false, 4, NULL),
 ('CL-204-009', 'Cannot sign in', 'A student could not sign in to the computer.', 'Low', 'Rejected', true, 14, 'Not a hardware fault. The account password had expired; the user was shown how to reset it.'),
 ('CL-204-024', 'Hard drive failure', 'Clicking noise, then the computer reports that no boot drive was found.', 'High', 'In Progress', true, 10, NULL),
 ('CL-204-031', 'Loud fan and slow after an hour', 'The fan is very loud and the computer becomes slow after about an hour of use.', 'Medium', 'Resolved', true, 40, 'Dust removed from the fan and heatsink; temperatures are normal again.');

CREATE TEMP TABLE demo_maintenance (
    tag text, report_title text, mtype text, mstatus text, descr text, action_taken text, result text, cost numeric(12,2), days_ago int
) ON COMMIT DROP;

INSERT INTO demo_maintenance VALUES
 ('CL-201-021', 'Power supply failure', 'Replacement', 'In Progress', 'Replace the failed power supply.', 'Testing the unit with a spare power supply; new unit on order.', NULL, 0, 4),
 ('CL-201-028', 'USB ports not working', 'Inspection', 'In Progress', 'Check the USB ports and the front-panel cable.', 'Reseating the front-panel cable; testing every port.', NULL, 0, 2),
 ('CL-202-019', 'Overheating and shutting down', 'Cleaning', 'In Progress', 'Clean the dust and replace the thermal paste.', 'CPU cooler removed and cleaned; waiting for new thermal paste.', NULL, 150.00, 5),
 ('CL-202-030', 'Keyboard and mouse not responding', 'Replacement', 'Completed', 'Replace the keyboard and mouse.', 'Installed a new keyboard and mouse.', 'Working normally after 30 minutes of testing.', 1200.00, 25),
 ('CL-204-024', 'Hard drive failure', 'Replacement', 'In Progress', 'Replace the failed hard drive and reinstall Windows.', 'Replacement drive installed; reinstalling Windows.', NULL, 2800.00, 6),
 ('CL-204-031', 'Loud fan and slow after an hour', 'Cleaning', 'Completed', 'Clean the fan and heatsink.', 'Removed dust and applied new thermal paste.', 'Temperatures are normal under load.', 0, 36),
 ('CL-203-030', NULL, 'Preventive Maintenance', 'Completed', 'Routine inspection and cleaning (not linked to a report).', 'Cleaned the inside of the case and checked Windows updates.', 'No problems found.', 0, 20),
 ('CL-203-033', 'Burning smell from the unit', 'Inspection', 'Scheduled', 'Open the case and inspect the motherboard for burn marks.', NULL, NULL, 0, 0);

DO $$
DECLARE
    r record; m record;
    v_eq int; v_lab int; v_rep int; v_mid int; v_reporter int; v_tech int;
    v_ts timestamp; v_prev text; v_step text; v_steps text[]; v_i int;
BEGIN
    SELECT user_id INTO v_reporter FROM users WHERE username = 'john.longalong';
    SELECT user_id INTO v_tech FROM users WHERE username = 'shaznay.ojeda';

    FOR r IN SELECT * FROM demo_reports ORDER BY days_ago DESC LOOP
        SELECT equipment_id, laboratory_id INTO v_eq, v_lab FROM equipment WHERE asset_tag = r.tag;
        v_ts := CURRENT_TIMESTAMP - make_interval(days => r.days_ago);

        INSERT INTO technical_reports (equipment_id, laboratory_id, reported_by, assigned_technician_id, issue_title, issue_description,
                                       priority, status, submitted_at, updated_at, resolved_at, resolution_notes)
        VALUES (v_eq, v_lab, v_reporter, CASE WHEN r.assigned THEN v_tech END, r.title, r.descr, r.priority, r.status, v_ts,
                CASE WHEN r.status = 'Pending' THEN v_ts ELSE v_ts + interval '1 day' END,
                CASE WHEN r.status = 'Resolved' THEN v_ts + interval '3 days' END, r.notes)
        RETURNING report_id INTO v_rep;

        INSERT INTO activity_logs (user_id, action, entity_type, entity_id, laboratory_id, old_value, new_value, details, logged_at)
        VALUES (v_reporter, 'REPORT_SUBMITTED', 'technical_report', v_rep, v_lab, NULL, 'Pending', r.priority || ': ' || r.title, v_ts);

        IF r.assigned THEN
            INSERT INTO activity_logs (user_id, action, entity_type, entity_id, laboratory_id, old_value, new_value, details, logged_at)
            VALUES (v_tech, 'REPORT_ASSIGNED', 'technical_report', v_rep, v_lab, NULL, 'Shaznay Ojeda', 'Assigned to Shaznay Ojeda', v_ts + interval '2 hours');
        END IF;

        v_steps := CASE r.status
                     WHEN 'Reviewing'   THEN ARRAY['Reviewing']
                     WHEN 'In Progress' THEN ARRAY['Reviewing', 'In Progress']
                     WHEN 'Resolved'    THEN ARRAY['Reviewing', 'In Progress', 'Resolved']
                     WHEN 'Rejected'    THEN ARRAY['Rejected']
                     ELSE ARRAY[]::text[] END;
        v_prev := 'Pending';
        v_i := 0;
        FOREACH v_step IN ARRAY v_steps LOOP
            v_i := v_i + 1;
            INSERT INTO activity_logs (user_id, action, entity_type, entity_id, laboratory_id, old_value, new_value, details, logged_at)
            VALUES (v_tech, 'REPORT_STATUS_CHANGED', 'technical_report', v_rep, v_lab, v_prev, v_step,
                    CASE WHEN v_step IN ('Resolved', 'Rejected') THEN r.notes END, v_ts + make_interval(hours => 2 + v_i * 6));
            v_prev := v_step;
        END LOOP;
    END LOOP;

    FOR m IN SELECT * FROM demo_maintenance ORDER BY days_ago DESC LOOP
        SELECT equipment_id, laboratory_id INTO v_eq, v_lab FROM equipment WHERE asset_tag = m.tag;
        v_rep := NULL;
        IF m.report_title IS NOT NULL THEN
            SELECT report_id INTO v_rep FROM technical_reports WHERE equipment_id = v_eq AND issue_title = m.report_title;
        END IF;
        v_ts := CURRENT_TIMESTAMP - make_interval(days => m.days_ago);

        INSERT INTO maintenance_records (equipment_id, report_id, technician_id, maintenance_type, maintenance_status, description,
                                         action_taken, result, cost, started_at, completed_at)
        VALUES (v_eq, v_rep, v_tech, m.mtype, m.mstatus, m.descr, m.action_taken, m.result, m.cost, v_ts,
                CASE WHEN m.mstatus = 'Completed' THEN v_ts + interval '1 day' END)
        RETURNING maintenance_id INTO v_mid;

        INSERT INTO activity_logs (user_id, action, entity_type, entity_id, laboratory_id, old_value, new_value, details, logged_at)
        VALUES (v_tech, 'MAINTENANCE_RECORDED', 'maintenance', v_mid, v_lab, NULL, m.mstatus, m.mtype || ' on ' || m.tag, v_ts);
    END LOOP;
END $$;

COMMIT;

-- Verification (expected: 15 reports, 8 maintenance records)
SELECT (SELECT COUNT(*) FROM technical_reports) AS reports,
       (SELECT COUNT(*) FROM maintenance_records) AS maintenance_records,
       (SELECT COUNT(*) FROM user_laboratories) AS lab_access_rows;
