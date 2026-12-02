-- =====================================================================
-- File 2 of 2: Import the supplied laboratory schedule records
-- NOTE: the project spec says 70 records, but the data supplied contains 68 rows (see README).
-- Run AFTER 01_schema_and_seed.sql.
-- =====================================================================
--
-- HOW TO USE
--   1. Run STEP A (creates the staging table).
--   2. (Already done below) the 68 rows are loaded into schedule_import_staging, exactly as supplied
--      (either INSERT statements or: \copy schedule_import_staging FROM 'schedules.csv' CSV HEADER).
--      Column order: laboratory_name, day_of_week, section_name, subject_code,
--                    professor_name, start_time, end_time
--      Example row:
--        INSERT INTO schedule_import_staging VALUES
--          ('COMLAB 1','Saturday','BSIT 1-9','<subject code>','<professor>','7:00 AM','11:00 AM');
--      Do NOT correct anything while loading. Keep the data as supplied.
--   3. Run STEP B (transforms into sections/subjects/professors/schedules and flags issues).
--   4. Run STEP C (verification: should report 68 rows).
--
-- Re-running STEP B is safe: duplicates are skipped by the UNIQUE constraints.
-- =====================================================================

-- ---------- STEP A ----------
CREATE TABLE IF NOT EXISTS schedule_import_staging (
    laboratory_name  VARCHAR(50)  NOT NULL,   -- 'COMLAB 1' .. 'COMLAB 4'
    day_of_week      VARCHAR(15)  NOT NULL,   -- 'Monday' .. 'Saturday'
    section_name     VARCHAR(50)  NOT NULL,   -- 'BSIT 1-9'
    subject_code     VARCHAR(50)  NOT NULL,
    professor_name   VARCHAR(100) NOT NULL,
    start_time       VARCHAR(15)  NOT NULL,   -- '7:00 AM'
    end_time         VARCHAR(15)  NOT NULL    -- '11:00 AM'
);

-- The 68 supplied rows, exactly as given (times converted from '7:00A' to '7:00 AM' only):
INSERT INTO schedule_import_staging (laboratory_name, day_of_week, section_name, subject_code, professor_name, start_time, end_time) VALUES
    ('COMLAB 1','MONDAY','BSIT 2-14','CC4','GARCIA, KIAN','7:00 AM','12:00 PM'),
    ('COMLAB 1','MONDAY','BSIT 2-11','IM101','APOSTOL, ROMMEL','3:00 PM','7:00 PM'),
    ('COMLAB 1','TUESDAY','BSCE 2-2','ENGG2','RESUSTA, CHRISTIAN JOHN','7:30 AM','11:00 AM'),
    ('COMLAB 1','TUESDAY','BSCE 2-7','ENGG2','RESUSTA, CHRISTIAN JOHN','11:00 AM','2:30 PM'),
    ('COMLAB 1','TUESDAY','BSIT 2-12','IM101','APOSTOL, ROMMEL','3:00 PM','7:00 PM'),
    ('COMLAB 1','WEDNESDAY','BSIT 2-13','IM101','APOSTOL, ROMMEL','3:00 PM','7:00 PM'),
    ('COMLAB 1','THURSDAY','BSEE 2-4','EE CP 1','BATU, ALWYN JOHN','7:30 AM','11:00 AM'),
    ('COMLAB 1','THURSDAY','BSCE 2-4','ENGG2','RESUSTA, CHRISTIAN JOHN','11:00 AM','2:30 PM'),
    ('COMLAB 1','THURSDAY','BSIT 2-14','IM101','APOSTOL, ROMMEL','3:00 PM','7:00 PM'),
    ('COMLAB 1','FRIDAY','BSIT 2-5','PF101','CLAOUR, JULIUS','8:30 AM','12:00 PM'),
    ('COMLAB 1','FRIDAY','BSIT 2-15','IM101','APOSTOL, ROMMEL','3:00 PM','7:00 PM'),
    ('COMLAB 1','SATURDAY','BSIT 1-9','CC1','ALQUIZAR, ELIZAH','7:00 AM','11:00 AM'),
    ('COMLAB 1','SATURDAY','BSIT 3-7','CC106','ROCA, HANZ BRUEN','10:30 AM','2:00 PM'),
    ('COMLAB 1','SATURDAY','BSIT 1-10','CC1','ALQUIZAR, ELIZAH','1:00 PM','5:00 PM'),
    ('COMLAB 1','SATURDAY','BSIT 3-8','CC106','ROCA, HANZ BRUEN','3:30 PM','7:00 PM'),
    ('COMLAB 1','SATURDAY','BSIT 3-10','CC106','ROCA, HANZ BRUEN','6:30 PM','8:30 PM'),
    ('COMLAB 2','MONDAY','BSIT 1-14','CC2','OLEA, JOHN PAUL','8:00 AM','12:00 PM'),
    ('COMLAB 2','MONDAY','BSIT 1-11','CC2','OLEA, JOHN PAUL','1:30 PM','5:30 PM'),
    ('COMLAB 2','MONDAY','BSIT 2-10','NET101','DE GUZMAN, RIO JAMES','5:30 PM','8:30 PM'),
    ('COMLAB 2','TUESDAY','BSIT 1-15','CC2','OLEA, JOHN PAUL','8:00 AM','12:00 PM'),
    ('COMLAB 2','TUESDAY','BSIT 2-5','NET101','AGBAYANI, DIOMIL','1:30 PM','5:30 PM'),
    ('COMLAB 2','TUESDAY','BSIT 2-7','NET101','AGBAYANI, DIOMIL','5:00 PM','8:30 PM'),
    ('COMLAB 2','WEDNESDAY','BSIT 1-5','CC2','ALEJANDRO, ROSALIE','8:30 AM','12:30 PM'),
    ('COMLAB 2','WEDNESDAY','BSIT 1-6','CC2','ALEJANDRO, ROSALIE','1:30 PM','5:30 PM'),
    ('COMLAB 2','WEDNESDAY','BSEE','MATEO, A','MATEO, A','6:30 PM','8:30 PM'),
    ('COMLAB 2','THURSDAY','BSIT 1-3','CC2','ALEJANDRO, ROSALIE','8:00 AM','12:00 PM'),
    ('COMLAB 2','THURSDAY','BSIT 1-4','CC2','ALEJANDRO, ROSALIE','3:30 PM','7:30 PM'),
    ('COMLAB 2','FRIDAY','BSIT 1-11','CC1','ALQUIZAR, ELIZAH','7:30 AM','11:30 AM'),
    ('COMLAB 2','FRIDAY','BSIT 3-10','IT EL 3','GONZALES, EDD FERNAN','1:30 PM','5:30 PM'),
    ('COMLAB 2','FRIDAY','BSIT 3-6','IT EL 3','GONZALES, EDD FERNAN','5:00 PM','8:30 PM'),
    ('COMLAB 2','SATURDAY','BSIT 1-1','CC2','ALEJANDRO, ROSALIE','8:00 AM','12:00 PM'),
    ('COMLAB 2','SATURDAY','BSIT 1-2','CC2','ALEJANDRO, ROSALIE','1:30 PM','5:30 PM'),
    ('COMLAB 3','MONDAY','BSIT 1-1','CC1','PEREZ, ASHLEY','8:00 AM','12:00 PM'),
    ('COMLAB 3','MONDAY','BSIT 1-2','CC1','PEREZ, ASHLEY','1:30 PM','5:30 PM'),
    ('COMLAB 3','MONDAY','BSIT 3-4','PF102','ANDES, DENNIS','5:30 PM','8:30 PM'),
    ('COMLAB 3','TUESDAY','BSIT 1-3','CC1','PEREZ, ASHLEY','8:00 AM','12:00 PM'),
    ('COMLAB 3','TUESDAY','BSIT 1-4','CC1','PEREZ, ASHLEY','1:00 PM','5:00 PM'),
    ('COMLAB 3','TUESDAY','BSIT 3-4','PF102','ANDES, DENNIS','6:30 PM','8:30 PM'),
    ('COMLAB 3','WEDNESDAY','BSIT 3-5','CC106','LANDONG, FRAN-DEE','8:00 AM','12:00 PM'),
    ('COMLAB 3','WEDNESDAY','BSIT 3-4','CC106','LANDONG, FRAN-DEE','1:00 PM','5:00 PM'),
    ('COMLAB 3','WEDNESDAY','BSIT 3-5','PF102','ANDES, DENNIS','6:00 PM','8:30 PM'),
    ('COMLAB 3','THURSDAY','BSIT 2-15','CC4','GARCIA, KIAN','8:00 AM','12:00 PM'),
    ('COMLAB 3','THURSDAY','BSIT 2-13','CC4','GARCIA, KIAN','1:00 PM','5:00 PM'),
    ('COMLAB 3','THURSDAY','BSIT 3-5','PF102','ANDES, DENNIS','6:30 PM','8:30 PM'),
    ('COMLAB 3','FRIDAY','BSIT 2-10','IM101','DELOS REYES, GABRIEL','7:30 AM','11:30 AM'),
    ('COMLAB 3','FRIDAY','BSIT 2-4','IM101','DELOS REYES, GABRIEL','1:00 PM','5:00 PM'),
    ('COMLAB 3','FRIDAY','BSIT 3-10','CC106','ROCA, HANZ BRUEN','5:30 PM','8:30 PM'),
    ('COMLAB 3','SATURDAY','BSIT 3-6','PF102','ANDES, DENNIS','7:00 AM','10:30 AM'),
    ('COMLAB 3','SATURDAY','BSIT 3-9','PF102','LACISTE, MAY ANN','10:00 AM','1:30 PM'),
    ('COMLAB 3','SATURDAY','BSIT 3-7','PF102','ANDES, DENNIS','1:00 PM','4:30 PM'),
    ('COMLAB 3','SATURDAY','BSIT 3-11','PF102','LACISTE, MAY ANN','5:30 PM','8:30 PM'),
    ('COMLAB 4','MONDAY','BSCE 2-1','ENGG2','RESUSTA, CHRISTIAN JOHN','7:00 AM','10:30 AM'),
    ('COMLAB 4','MONDAY','BSEE 4-2','EE 24','BARBERAN, MAE','12:30 PM','4:30 PM'),
    ('COMLAB 4','MONDAY','BSEE 4-7','EE 24','BELLEZA, MARLON','5:30 PM','8:30 PM'),
    ('COMLAB 4','TUESDAY','BSIT 1-5','CC1','VICENTUAN, AEON JADE','8:00 AM','12:00 PM'),
    ('COMLAB 4','TUESDAY','BSIT 1-7','CC1','VICENTUAN, AEON JADE','1:00 PM','5:00 PM'),
    ('COMLAB 4','TUESDAY','BSEE','MATEO, A','MATEO, A','6:00 PM','8:30 PM'),
    ('COMLAB 4','WEDNESDAY','BSIT 3-2','IPT1-2','FRANCISCO, PATRICK LUIS','12:30 PM','4:00 PM'),
    ('COMLAB 4','WEDNESDAY','BSIT 3-2','RESEARCH 1','FRANCISCO, PATRICK LUIS','5:30 PM','8:30 PM'),
    ('COMLAB 4','THURSDAY','BSIT 1-6','CC1','VICENTUAN, AEON JADE','8:00 AM','12:00 PM'),
    ('COMLAB 4','THURSDAY','BSIT 2-9','NET101','DE GUZMAN, RIO JAMES','6:00 PM','8:30 PM'),
    ('COMLAB 4','FRIDAY','BSIT 2-15','PF101','LOR, JOHN CHRISTIAN','8:00 AM','11:30 AM'),
    ('COMLAB 4','FRIDAY','BSIT 2-10','PF101','LOR, JOHN CHRISTIAN','1:30 PM','5:00 PM'),
    ('COMLAB 4','FRIDAY','BSIT 2-9','NET101','DE GUZMAN, RIO JAMES','5:30 PM','8:30 PM'),
    ('COMLAB 4','SATURDAY','BSIT 1-7','CC2','NAVA, DENNIS','7:00 AM','10:30 AM'),
    ('COMLAB 4','SATURDAY','BSIT 2-4','PF101','CLAOUR, JULIUS','10:00 AM','2:00 PM'),
    ('COMLAB 4','SATURDAY','BSIT 1-7','CC2','NAVA, DENNIS','1:30 PM','5:00 PM'),
    ('COMLAB 4','SATURDAY','BSIT 2-4','CC4','DELLIMA, OLIVER','5:30 PM','8:30 PM');

-- ---------- STEP B ----------
BEGIN;

INSERT INTO sections (section_name, course, year_level)
SELECT s.section_name,
       split_part(s.section_name, ' ', 1),
       CASE WHEN s.section_name ~ '^[A-Za-z]+ [0-9]+-'
            THEN (regexp_match(s.section_name, '^[A-Za-z]+ ([0-9]+)-'))[1]::SMALLINT END
FROM (SELECT DISTINCT TRIM(section_name) AS section_name FROM schedule_import_staging) s
ON CONFLICT (section_name) DO NOTHING;

INSERT INTO subjects (subject_code)
SELECT DISTINCT TRIM(subject_code) FROM schedule_import_staging
ON CONFLICT (subject_code) DO NOTHING;

INSERT INTO professors (professor_name)
SELECT DISTINCT TRIM(professor_name) FROM schedule_import_staging
ON CONFLICT (professor_name) DO NOTHING;

INSERT INTO laboratory_schedules
       (laboratory_id, section_id, subject_id, professor_id, day_of_week, start_time, end_time)
SELECT l.laboratory_id, sec.section_id, sub.subject_id, p.professor_id,
       INITCAP(TRIM(st.day_of_week)),
       to_timestamp(UPPER(TRIM(st.start_time)), 'HH12:MI AM')::TIME,
       to_timestamp(UPPER(TRIM(st.end_time)),   'HH12:MI AM')::TIME
FROM schedule_import_staging st
JOIN laboratories l  ON l.laboratory_name = UPPER(TRIM(st.laboratory_name))
JOIN sections sec    ON sec.section_name  = TRIM(st.section_name)
JOIN subjects sub    ON sub.subject_code  = TRIM(st.subject_code)
JOIN professors p    ON p.professor_name  = TRIM(st.professor_name)
ON CONFLICT ON CONSTRAINT ux_schedule_no_duplicate DO NOTHING;

-- Flag overlaps (both rows of each pair) using the specified overlap rule
INSERT INTO schedule_review_flags (schedule_id, related_schedule_id, flag_type, note)
SELECT c.schedule_id_a, c.schedule_id_b, 'Time Overlap',
       'Overlaps with schedule_id ' || c.schedule_id_b || ' (same laboratory and day)'
FROM v_schedule_conflicts c
ON CONFLICT DO NOTHING;

INSERT INTO schedule_review_flags (schedule_id, related_schedule_id, flag_type, note)
SELECT c.schedule_id_b, c.schedule_id_a, 'Time Overlap',
       'Overlaps with schedule_id ' || c.schedule_id_a || ' (same laboratory and day)'
FROM v_schedule_conflicts c
ON CONFLICT DO NOTHING;

-- Flag questionable entries: subject code identical to the professor name, or containing a comma
-- (e.g. COMLAB 2 Wednesday BSEE record with 'MATEO, A' in both fields)
INSERT INTO schedule_review_flags (schedule_id, flag_type, note)
SELECT ls.schedule_id, 'Questionable Entry',
       'Subject code "' || sub.subject_code || '" looks like a professor name or is identical to it'
FROM laboratory_schedules ls
JOIN subjects sub   ON sub.subject_id   = ls.subject_id
JOIN professors p   ON p.professor_id   = ls.professor_id
WHERE sub.subject_code = p.professor_name
   OR sub.subject_code LIKE '%,%'
ON CONFLICT DO NOTHING;

COMMIT;

-- ---------- STEP C: verification ----------
SELECT (SELECT COUNT(*) FROM schedule_import_staging) AS staged_rows,
       (SELECT COUNT(*) FROM laboratory_schedules)    AS imported_rows;   -- both should be 68

-- Rows that did not import (bad lab name, unparseable time, or exact duplicates):
-- SELECT st.* FROM schedule_import_staging st
-- LEFT JOIN laboratories l ON l.laboratory_name = UPPER(TRIM(st.laboratory_name))
-- WHERE l.laboratory_id IS NULL;

-- Review list for the administrator:
-- SELECT f.flag_id, l.laboratory_name, ls.day_of_week, sec.section_name, sub.subject_code,
--        p.professor_name, ls.start_time, ls.end_time, f.flag_type, f.note
-- FROM schedule_review_flags f
-- JOIN laboratory_schedules ls ON ls.schedule_id = f.schedule_id
-- JOIN laboratories l ON l.laboratory_id = ls.laboratory_id
-- JOIN sections sec   ON sec.section_id  = ls.section_id
-- JOIN subjects sub   ON sub.subject_id  = ls.subject_id
-- JOIN professors p   ON p.professor_id  = ls.professor_id
-- ORDER BY l.laboratory_name, ls.day_of_week, ls.start_time;
