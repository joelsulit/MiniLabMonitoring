-- =====================================================================
-- 04_equipment_seed.sql: the desktop computers of the four laboratories
-- Run AFTER 01_schema_and_seed.sql (and 02). Safe to run only once (asset tags are unique).
-- =====================================================================
-- NAMING: the asset tag is the computer name, in the lab's own pattern  CL-<room>-<number>  (example from the
-- real report: CL-203-030). ASSUMPTION: COMLAB 1 = room 201, COMLAB 2 = 202, COMLAB 3 = 203, COMLAB 4 = 204.
-- If your room numbers differ, change the rooms in the VALUES list below before running.
--
-- COUNT per laboratory (within the 30-35 you described):  COMLAB 1 = 32, COMLAB 2 = 35, COMLAB 3 = 35, COMLAB 4 = 33  (135 computers)
--
-- SPECIFICATIONS:
--   Variant A (most computers): copied from the DirectX Diagnostic report of CL-203-030:
--       MAXSUN MS-Challenger H6 10M-D, Intel Core i5-12400 (the report prints "15-12400"; this is the i5), 8 GB RAM,
--       Windows 11 Home 64-bit (Build 26100), DirectX 12, BIOS 5.27, generic 700 W power supply, Logitech keyboard and mouse.
--   Variant B (about 1 in 6): Intel Core i3-12100, 8 GB RAM, otherwise like A.             <- PLACEHOLDER numbers, verify
--   Variant C (8 older units):  Intel Core i3-10105, 4 GB RAM, Windows 10 Pro, 500 W PSU.   <- PLACEHOLDER numbers, verify
--   Only CL-203-030 was measured. Replace the others with the real figures as you inspect each PC
--   (Equipment Inventory > Edit > Specifications).
-- Purchase dates, costs and serial numbers were not supplied, so they are left empty on purpose.
-- =====================================================================

BEGIN;

INSERT INTO equipment (asset_tag, equipment_name, category_id, brand, model, laboratory_id, specifications, remarks)
SELECT s.tag,
       'Desktop Computer ' || s.tag,
       (SELECT category_id FROM equipment_categories WHERE category_name = 'Desktop Computer'),
       'MAXSUN',
       CASE s.variant WHEN 'C' THEN 'MS-Challenger H410M-D' ELSE 'MS-Challenger H6 10M-D' END,
       s.lab_id,
       CASE s.variant
         WHEN 'A' THEN 'CPU: Intel Core i5-12400 (6 cores / 12 threads, ~2.5 GHz) | RAM: 8 GB | OS: Windows 11 Home 64-bit (Build 26100) | DirectX 12 | BIOS 5.27 | PSU: Generic 700 W | Peripherals: Logitech keyboard and mouse (OEM)'
         WHEN 'B' THEN 'CPU: Intel Core i3-12100 (4 cores / 8 threads, ~3.3 GHz) | RAM: 8 GB | OS: Windows 11 Home 64-bit | DirectX 12 | BIOS 5.27 | PSU: Generic 700 W | Peripherals: Logitech keyboard and mouse (OEM)'
         ELSE      'CPU: Intel Core i3-10105 (4 cores / 8 threads, ~3.7 GHz) | RAM: 4 GB | OS: Windows 10 Pro 64-bit | DirectX 12 | BIOS 4.80 | PSU: Generic 500 W | Peripherals: Logitech keyboard and mouse (OEM)'
       END,
       CASE WHEN s.tag = 'CL-203-030' THEN 'Specifications taken from the DirectX Diagnostic report of 20 Nov 2026.' END
FROM (
    SELECT t.tag, t.lab_id,
           CASE WHEN t.tag IN ('CL-201-014','CL-201-030','CL-202-009','CL-202-026','CL-203-006','CL-203-021','CL-204-016','CL-204-028') THEN 'C'
                WHEN t.n % 6 = 0 AND t.tag <> 'CL-203-030' THEN 'B'
                ELSE 'A' END AS variant
    FROM (
        SELECT l.lab_id, n, format('CL-%s-%s', l.room, lpad(n::text, 3, '0')) AS tag
        FROM (VALUES (1, '201', 32), (2, '202', 35), (3, '203', 35), (4, '204', 33)) AS l(lab_id, room, qty)
        CROSS JOIN LATERAL generate_series(1, l.qty) AS n
    ) t
) s;

-- First status of every computer, recorded two months ago (history is append-only).
INSERT INTO equipment_status (equipment_id, physical_condition, availability, remarks, updated_by, updated_at)
SELECT e.equipment_id, 'Good', 'Available', 'Initial status recorded at registration',
       (SELECT user_id FROM users WHERE username = 'joel.sulit'), CURRENT_TIMESTAMP - interval '60 days'
FROM equipment e
WHERE e.asset_tag LIKE 'CL-20_-___';

-- DEMO STATUS CHANGES: computers that are not working or need assistance, so the dashboards,
-- monitoring screen and history tab have something to show. Remove this block for real use.
INSERT INTO equipment_status (equipment_id, physical_condition, availability, remarks, updated_by, updated_at)
SELECT e.equipment_id, v.cond, v.avail, v.remarks,
       (SELECT user_id FROM users WHERE username = 'shaznay.ojeda'),
       CURRENT_TIMESTAMP - make_interval(days => v.days_ago)
FROM (VALUES
    -- COMLAB 1
    ('CL-201-007',  6, 'Poor',    'Unavailable',       'No display on startup. Taken out of use until inspected.'),
    ('CL-201-014', 20, 'Fair',    'Available',         'Slow and freezes when several programs are open (only 4 GB RAM).'),
    ('CL-201-021',  9, 'Damaged', 'Unavailable',       'Power supply failed. Unit unusable.'),
    ('CL-201-021',  4, 'Damaged', 'Under Maintenance', 'Power supply replacement in progress.'),
    ('CL-201-028',  3, 'Poor',    'Unavailable',       'USB ports not working: keyboard and mouse not detected.'),
    -- COMLAB 2
    ('CL-202-003',  2, 'Damaged', 'Unavailable',       'Does not power on.'),
    ('CL-202-011',  8, 'Fair',    'Available',         'Network connection drops every few minutes. Usable for offline work.'),
    ('CL-202-019',  7, 'Poor',    'Unavailable',       'Overheating and sudden shutdowns.'),
    ('CL-202-019',  5, 'Poor',    'Under Maintenance', 'Cleaning and thermal paste replacement in progress.'),
    ('CL-202-030', 30, 'Fair',    'Unavailable',       'Keyboard and mouse not responding.'),
    ('CL-202-030', 24, 'Good',    'Available',         'New keyboard and mouse installed. Back in service.'),
    -- COMLAB 3
    ('CL-203-012',  5, 'Poor',    'Unavailable',       'Windows does not start (stuck on the repair screen).'),
    ('CL-203-027', 11, 'Fair',    'Available',         'Windows updates keep failing; needs a clean reinstall.'),
    ('CL-203-030',  1, 'Excellent','Available',        'Specifications verified with the DirectX Diagnostic report.'),
    ('CL-203-033',  1, 'Damaged', 'Unavailable',       'Burning smell from the case. Motherboard suspected. Do not power on.'),
    -- COMLAB 4
    ('CL-204-005',  4, 'Poor',    'Unavailable',       'Shuts down randomly after about 20 minutes.'),
    ('CL-204-016', 15, 'Fair',    'Available',         'Very slow (only 4 GB RAM).'),
    ('CL-204-024', 10, 'Damaged', 'Unavailable',       'Hard drive failure: no boot drive found.'),
    ('CL-204-024',  6, 'Damaged', 'Under Maintenance', 'Replacement hard drive installed; reinstalling Windows.'),
    ('CL-204-031', 40, 'Fair',    'Unavailable',       'Very loud fan and overheating.'),
    ('CL-204-031', 35, 'Excellent','Available',        'Cleaned and tested. Running normally.')
) AS v(tag, days_ago, cond, avail, remarks)
JOIN equipment e ON e.asset_tag = v.tag;

COMMIT;

-- Verification (expected: 32, 35, 35, 33 and 135 in total)
SELECT l.laboratory_name, COUNT(e.equipment_id) AS computers
FROM laboratories l LEFT JOIN equipment e ON e.laboratory_id = l.laboratory_id
GROUP BY l.laboratory_id, l.laboratory_name ORDER BY l.laboratory_id;
