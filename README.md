# PLV-CEIT Computer Laboratory Equipment Monitoring and Technical Reporting System

C# **WPF** desktop application (.NET, XAML) with a **PostgreSQL** database, Npgsql/ADO.NET and BCrypt.
Layered design: `Views` (XAML + code-behind) -> `Services` (business rules, permissions) -> `Repositories` (SQL) -> PostgreSQL.

> **Status: written but not yet compiled or run.** The code was produced without access to Visual Studio, .NET or PostgreSQL.
> Expect to fix a few compile errors or typos on first build, and run the test checklist below before the presentation.

## 1. Requirements
- Windows 10/11, Visual Studio 2022 17.14+ (or Visual Studio 2026) with the **.NET desktop development** workload
- .NET 10 SDK (if you only have .NET 8, change `TargetFramework` in `MiniLabMonitoring.csproj` to `net8.0-windows`)
- PostgreSQL 14 or newer + pgAdmin

## 2. Create the database
1. In pgAdmin (connected to the `postgres` database) run:
   `CREATE DATABASE plv_ceit_equipment_monitoring ENCODING 'UTF8';`
2. Open a Query Tool on **plv_ceit_equipment_monitoring** and run, in this order:
   1. `Database/01_schema_and_seed.sql`  (tables, roles, 4 laboratories, categories, 39 users)
   2. `Database/02_schedule_import.sql`  (imports the 68 supplied schedule rows and shows `68 / 68`)
   3. `Database/04_equipment_seed.sql`  (135 desktop computers: COMLAB 1 = 32, COMLAB 2 = 35, COMLAB 3 = 35, COMLAB 4 = 33)
   4. `Database/05_demo_reports_and_maintenance.sql`  (OPTIONAL demo data: 15 technical reports in every state, 8 maintenance records, and laboratory access for the three demo accounts)

   Scripts 04 and 05 were run against PostgreSQL 16 and produced the expected counts. Script 03 is for Supabase only (section 4b).

## 3. Configure the connection (no credentials in source code)
Edit `appsettings.json` (it is git-ignored; `appsettings.example.json` is the template):
```json
{ "Database": { "Host": "localhost", "Port": 5432, "Database": "plv_ceit_equipment_monitoring",
                "Username": "postgres", "Password": "YOUR_PASSWORD" },
  "Setup": { "Code": "choose-a-one-time-code" } }
```
Environment variables override the file: `PLV_DB_HOST`, `PLV_DB_PORT`, `PLV_DB_NAME`, `PLV_DB_USER`, `PLV_DB_PASSWORD`, `PLV_SETUP_CODE`.

## 4. First run
1. Open `MiniLabMonitoring.csproj` in Visual Studio, restore NuGet packages, press F5.
2. Because no password is stored in SQL, the app shows **First-time Administrator Setup**. Enter the setup code from `appsettings.json` and choose a password for `joel.sulit` (System Administrator).
3. Sign in as `joel.sulit`. In **User Management**:
   - **Reset password** for `shaznay.ojeda` (VITS Officer), `john.longalong` (Technical Officer), `rodel.laguna` (Viewer). A one-time password is shown once; each person must change it at first sign-in.
   - **Laboratory access**: assign laboratories to those three accounts. Until then they see no laboratory data (only administrators see everything).
   - The other 35 roster accounts are *Pending* (no role, inactive). Use **Edit** to assign a role and activate them when their responsibilities are confirmed.

## 4b. Using Supabase (cloud PostgreSQL) instead of a local database
1. supabase.com > New project (choose the region nearest you, e.g. Singapore). Save the **database password**.
2. Project > **Connect** > **Session pooler**: copy host (`aws-0-...pooler.supabase.com`), port **5432** and user (`postgres.<project-ref>`).
3. SQL Editor: run `01_schema_and_seed.sql`, `02_schedule_import.sql`, `04_equipment_seed.sql`, optionally `05_demo_reports_and_maintenance.sql`, and last **`03_supabase_security.sql`**. (Skip `CREATE DATABASE`: Supabase's database is called `postgres`.)
4. Copy `appsettings.example.json` to `appsettings.json` and fill in the host, user, password, setup code. Keep `"SslMode": "Require"` (encrypted connection; Npgsql 9 no longer needs a separate trust setting).
5. Free projects pause after about a week without activity: open the Supabase dashboard and press Restore before a demo.
6. Never commit `appsettings.json` or share the password; anyone who has it can bypass the app's permissions.

## 5. Roles (enforced in services, not only by hiding buttons)
| | Admin | VITS Officer | Technical Officer | Viewer |
|---|---|---|---|---|
| Dashboard, laboratories (own labs), equipment view | yes | yes | yes | yes |
| Schedules view | yes | - | yes | yes |
| Manage laboratories / equipment / schedules / users, reports module, activity logs | yes | - | - | - |
| Update equipment condition and availability | yes | yes | - | - |
| Submit technical reports | yes | - | yes (own labs) | - |
| Assign VITS officer / change report status | yes | yes | - | - |
| Record and update maintenance | yes | yes | - | - |
| View maintenance, report lists | yes | yes | yes (own reports) | yes |

Permissions live in `Models/Admin.cs`, `VITS Officer.cs`, `TechnicalOfficer.cs`, `Viewer.cs`. Change them there if your instructor's matrix differs.

## 5b. The computers
- Asset tag = computer name, in the laboratory's own pattern `CL-<room>-<number>` (for example `CL-203-030`). **Assumption:** COMLAB 1 = room 201, COMLAB 2 = 202, COMLAB 3 = 203, COMLAB 4 = 204. Change the rooms in `04_equipment_seed.sql` if yours differ.
- Only **CL-203-030** was measured (MAXSUN MS-Challenger H6 10M-D, Intel Core i5-12400, 8 GB RAM, Windows 11 Home 64-bit build 26100, DirectX 12, BIOS 5.27, generic 700 W PSU, Logitech keyboard and mouse). The report printed "15-12400"; it is the i5. All other computers use this spec, except about 1 in 6 (i3-12100) and 8 older units (i3-10105, 4 GB RAM, Windows 10 Pro). Those numbers are **placeholders: replace them with the real values** (Equipment Inventory > Edit > Specifications).
- Purchase dates, costs and serial numbers were not supplied and are empty.
- Demo problems (script 04 status changes and script 05): 13 computers have a fault or need assistance, for example CL-202-003 (does not power on), CL-203-033 (burning smell), CL-201-014 (slow, 4 GB RAM). Reports, costs and names in script 05 are sample data.

## 6. Data issues found (kept exactly as supplied, flagged for review)
- The spec says **70** schedule rows; **68** were supplied. All 68 are imported.
- **10 overlapping pairs** exist (the spec named 3): COMLAB 1 Saturday (4 pairs), COMLAB 2 Tuesday and Friday (1 each), COMLAB 3 Saturday (2), COMLAB 4 Saturday (2).
- COMLAB 2 Wednesday and COMLAB 4 Tuesday: the BSEE rows have `MATEO, A` as both subject code and professor, and the section has no year-section.
- The roster lists "Joel IV" in the First Name column; it was preserved that way.
In the Schedule screen overlaps are red, odd entries yellow; **Mark reviewed** records the administrator's acknowledgement without changing the schedule.

## 7. Manual test checklist
| # | Test | Expected |
|---|---|---|
| 1 | Wrong password / unknown user | Generic "Invalid username or password"; LOGIN_FAILED logged |
| 2 | Sign in as each role | Sidebar shows only permitted items |
| 3 | Viewer: look for Add/Edit/Delete buttons | None visible; services also refuse |
| 4 | Register equipment, duplicate asset tag | Second attempt rejected |
| 5 | Edit / delete equipment without history, then with a report | Delete blocked when reports or maintenance exist |
| 6 | Update condition/availability twice | History shows both rows with user and time |
| 7 | Add schedule overlapping an existing one | Warning lists conflicts; saves only after confirmation |
| 8 | Edit/delete schedule | Delete asks for confirmation |
| 9 | Staff submits report for equipment in an assigned lab, then in an unassigned lab | First works (lab auto-detected); second refused |
| 10 | VITS Officer assigns self, changes status Pending -> Reviewing -> In Progress | Each change appears in report history |
| 11 | Resolve report without completed maintenance | Blocked with explanation |
| 12 | Record maintenance linked to the report, set Completed, then resolve | Report resolves; equipment status updated if chosen |
| 13 | Reports screen: generate each of the 7 reports, export CSV | Rows shown; CSV opens in Excel |
| 14 | Create user, reset password, deactivate, try to deactivate yourself | Temp password shown once; self-deactivation refused |
| 15 | Close and reopen the app | All data still present |
| 15b | Dashboard as Admin after scripts 04 and 05 | 135 computers, 126 available, 3 under maintenance, 4 damaged, 5 pending reports |
| 15c | Search "i3" in Equipment Inventory; open CL-203-030 details | Matching computers; specifications shown |
| 16 | Stop PostgreSQL, start the app | Friendly connection message (no credentials shown) |
| 16b | Open Equipment Inventory, Technical Reports and Laboratory Schedule | One tab per laboratory with a record count on each; selecting a row and pressing Edit or Details works on the open tab |
| 16c | Look at every table, with the window maximized and not | No horizontal scroll bar; long text wraps; alternating row shades; hover and selected rows look different |
| 16d | Click a row in Equipment Inventory, Technical Reports, Maintenance and Schedule | A panel slides in on the right with all details while the table stays visible; X closes it; clicking another row updates it |
| 17 | Leave required fields empty / invalid time such as 25:00 | Validation messages |

## 7b. OOP evidence for the defense
Open `OOP_GUIDELINES.cs` (the brief's guidelines copied into the code) and `Docs/OOP_MAP.md` (every `[OOP: ...]` tag with its file and line, plus ten-second answers). In Visual Studio press Ctrl+Shift+F and search `[OOP:` to jump between them.

## 8. Project layout
```
Database/        01_schema_and_seed.sql, 02_schedule_import.sql
Configuration/   AppSettings.cs
Data/            DatabaseConnection.cs, DatabaseInitializer.cs, Sql.cs
Models/          User (+Admin, VITS Officer, TechnicalOfficer, Viewer), Laboratory, LaboratorySchedule, Equipment, ...
Repositories/    all SQL (parameterized), transactions for multi-record operations
Services/        permission checks, business rules, logging
Helpers/         PasswordHelper (BCrypt), ValidationHelper, PermissionHelper, Session, UiHelper
Views/           WPF windows and views (code-behind, no business rules)
Styles/          Colors, Buttons, DataGrid, Cards (navy / white / light gray / teal)
```
