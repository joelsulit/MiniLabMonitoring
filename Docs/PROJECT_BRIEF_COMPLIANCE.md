# Final Project Brief: compliance, roles and defense guide

**Project title:** Computer Laboratory Equipment Monitoring and Technical Reporting System for PLV-CEIT
**One-sentence purpose:** A C# WPF desktop application with a PostgreSQL database that lets the PLV-CEIT computer laboratories track their equipment, report and repair technical problems, and manage laboratory schedules.
**Group No.:** ______   **Group size:** 4 (Members 1-4 take roles 1-4; testing, documentation and rehearsal are shared)

## 1. Brief requirement -> where it is in the project -> how to show it
| Brief requirement | Where | Live demo |
|---|---|---|
| C# WPF (accepted project type) | `Views/*.xaml`, `Styles/` | Run the app |
| At least 3 meaningful features | Equipment monitoring, technical reporting workflow, maintenance, schedules, reports | Demo steps 3-8 below |
| Real database with CRUD | PostgreSQL; `Database/*.sql`, `Repositories/` | Add / edit / delete equipment and schedules |
| Data persists after restart | Everything is stored in PostgreSQL | Demo step 10: close and reopen |
| Every visible button works | All buttons wired; role-restricted buttons are hidden for roles that cannot use them | Sign in as each role |
| At least 3 classes beyond forms | `User`, `Equipment`, `LaboratorySchedule`, `TechnicalReport`, `MaintenanceRecord`, ... (15+) | Show `Models/` |
| Encapsulation | Private fields + validating properties: `User.cs`, `Equipment.cs`, `TechnicalReport.cs` | Open `Equipment.AssetTag` setter |
| Constructors and methods; logic out of click handlers | Views only collect input and call a Service; rules live in `Services/` and `Models/` | Open any `*_Click` handler: 3-5 lines |
| Inheritance / polymorphism | `User` (abstract) -> `Admin`, `VITS Officer`, `TechnicalOfficer`, `Viewer` override `HasPermission`, `GetDashboardSections`, `DashboardHeading`, `SeesOnlyOwnReports` | Sign in as two roles: different menus and dashboards from the same code |
| Organized structure (no SQL in buttons) | Views -> Services -> Repositories -> PostgreSQL | Show the folder structure |

C# business rules worth pointing out: schedule overlap rule (`LaboratorySchedule.OverlapsWith`), report workflow (`TechnicalReport.ChangeStatus`: illegal moves refused, "cannot resolve without completed maintenance"), maintenance rules (`MaintenanceRecord.UpdateProgress`: finished records are locked, completed needs a result), "cannot delete equipment that has history" and "cannot deactivate the last administrator" (services).

## 2. Rubric strategy (100 points)
| Criterion | Pts | What protects the points |
|---|---|---|
| Functionality | 25 | Run the full workflow in one story (demo script). Do not demo anything you have not tested. |
| OOP | 10 | Be ready to explain the `User` hierarchy and one validating property. |
| Database | 10 | Show the tables in pgAdmin, then the same data in the app, then restart. |
| Reliability | 10 | Test checklist in README.md section 7 completed and signed off; invalid input shows messages, no crashes. |
| UI/UX | 10 | Consistent navy/white/teal layout, role-based sidebar, filters on every list. |
| Report and deliverables | 5 | Source, both SQL files, PDF report, roles table (section 3). |
| Individual defense | 30 | Each member can explain and modify their own files (section 3 and 5). |

## 3. Roles (fill in the names; do not exchange members without permission)
| Member name | Role no. | Role | Feature / module owned | Files to know by heart |
|---|---|---|---|---|
| ____________ | 1 | Group Leader and Integrator | Login, first-time setup, navigation, permissions, final integration | `App.xaml.cs`, `MainWindow.*`, `LoginWindow.*`, `AuthenticationService.cs`, `Session.cs`, `PermissionHelper.cs`, `Dashboard*` |
| ____________ | 2 | UI / Developer | Screens, styles, dialogs, filters | `Views/*`, `Styles/*`, `FormDialog.cs`, `UiHelper.cs` |
| ____________ | 3 | OOP and Feature Developer | Classes and business rules | `Models/*`, `Services/*`, `ValidationHelper.cs`, `PasswordHelper.cs` |
| ____________ | 4 | Database Developer | Schema, seed data, SQL, connection | `Database/*.sql`, `Data/*`, `Repositories/*`, `AppSettings.cs` |

Shared (4-member group): testing, documentation, final rehearsal.
Suggested "own feature" split for the defense: M1 = authentication and dashboard; M2 = equipment and monitoring screens; M3 = technical reports and maintenance rules; M4 = schedules, reports and the database.

## 4. Live demo script (about 8 minutes)
1. Sign in as `joel.sulit` (Admin); show the full sidebar and dashboard.
2. User Management: assign laboratories; mention the four roles and pending accounts.
3. Equipment Inventory: register equipment (duplicate asset tag is rejected), edit it.
4. Equipment Monitoring: change condition/availability; show the history keeps both entries.
5. Laboratory Schedule: filter COMLAB 1 Saturday; show red overlap rows; add a conflicting schedule and show the warning.
6. Sign out, sign in as Technical Officer: submit a technical report (laboratory found automatically).
7. Sign in as VITS Officer: assign, change status, record maintenance, complete it, resolve the report.
8. Sign in as Viewer: everything read-only. Admin: generate a report and export CSV; show Activity Logs.
9. pgAdmin: show the rows behind what you just did.
10. Close and reopen the app: the data is still there.

## 5. Likely defense questions
- **M1:** Why check permissions in services as well as hiding buttons? How does the first-time admin password work? What does `Session` hold?
- **M2:** How does a view avoid containing business logic? How do filters reach the database? Why does `FormDialog` stay open on a validation error?
- **M3:** Why is `User` abstract? What does `override HasPermission` do? Where is the overlap rule and how does it work? Why must a report have completed maintenance before it is resolved?
- **M4:** Why parameterized queries? What is a transaction, and where did you use one? Why is `equipment_status` never updated, only inserted into? How is the connection string kept out of the code?
Anyone can be asked to modify a feature live: practise a small change (add a filter, rename a column, change a validation rule).

## 6. Scope warning
The brief rewards complete, working features over many screens. If testing shows a screen is unreliable close to the deadline, remove its button and menu item rather than leave it half-working (for example the three Reports sub-pages can be reduced to one). `maintenance_schedules` exists in the database as required by the design but has no screen; leave it or drop it consistently in the documentation.

## 7. PDF report outline
Title page and roles table; purpose and objectives; system overview and user roles; ER diagram and table list; class diagram (User hierarchy); screenshots of each module; test results (README checklist, with dates and tester names); setup instructions; limitations; member contributions.

## 8. Brief section 04 (OOP): evidence, point by point
| Brief wording | Evidence in the code | One-line answer for the defense |
|---|---|---|
| At least three meaningful classes | `User` + 4 subclasses, `Equipment`, `LaboratorySchedule`, `TechnicalReport`, `MaintenanceRecord`, `Laboratory`, `Section`, `EquipmentStatus` | Each has one job; classes that nothing used were deleted. |
| Encapsulation | `TechnicalReport.Status`, `MaintenanceRecord.MaintenanceStatus`, ids and timestamps have **private setters**; `Equipment.AssetTag`, `Equipment.PurchaseCost`, `User.Username` validate in the setter | "Other code cannot set a report to Resolved. It has to call `ChangeStatus`, which checks the rules." |
| Constructors | `TechnicalReport` and `MaintenanceRecord` each have a constructor for a new object and one that rebuilds it from the database; `User` subclasses take all fields | "The new-object constructor sets sensible defaults; the other one is used by the repository." |
| Methods vs click handlers | `TechnicalReport.ChangeStatus / AssignTo`, `MaintenanceRecord.UpdateProgress / Validate`, `LaboratorySchedule.OverlapsWith`, `EquipmentStatus.Require`; no `throw` for a business rule remains in any view | "A click handler gathers the input and calls a service. The rule is in the model." |
| Inheritance / polymorphism | abstract `User`; `Admin`, `VITS Officer`, `TechnicalOfficer`, `Viewer` override `HasPermission`, `GetDashboardSections`, `DashboardHeading`, `SeesOnlyOwnReports` | "The sidebar and dashboard ask the user object what it may see; they never check the role name." |
| Organized structure | Views -> Services -> Repositories -> PostgreSQL; SQL appears only in `Repositories/` and `Database/` | "Open `EquipmentView.Add_Click`: it builds an object and calls `_service.AddAsync`." |

Honest limits to know before the defense: the "Questionable Entry" test for schedules (subject code equals professor, or contains a comma) is written in SQL in `ScheduleRepository`, not in C#; and `Equipment`, `Laboratory` and `LaboratorySchedule` still use public setters for plain fields (ids, brand, model). Both are small and easy to explain if asked.

## 9. UI / UX design (rubric: "Readable, consistent layout; useful navigation and understandable labels", 10 points)
- **One layout on every list page:** title and one-sentence description, a filter card (each filter has a small caption above it), an action bar, then the table in its own card. Nothing is squeezed into a single row.
- **Actions are grouped by purpose** with thin dividers: create / edit / delete, then view, then workflow. Destructive buttons are red and always ask for confirmation.
- **Navigation:** sidebar grouped into LABORATORY, EQUIPMENT, TECHNICAL REPORTING, MAINTENANCE, REPORTS and ADMINISTRATION; it shows only what the signed-in role may use, and the open page has a teal marker.
- **Dashboard:** number cards grouped into EQUIPMENT and WORK IN PROGRESS and coloured by meaning (green good, amber waiting, red needs attention); detail tables sit in their own cards.
- **Tables:** taller rows, long text shortened with "..." and shown in full in a tooltip, soft selection colour, and a "no records" message instead of a blank grid.
- **Forms:** long forms are split under headings (for example Identification, Assignment and purchase, Notes, Initial status) and stay open when an input is invalid.
- **Colour:** navy, white, light gray and teal, as specified; red/yellow row tints only where something needs attention (schedule overlaps, critical reports, damaged equipment).

### UI spacing rules (second pass: "stop feeling compressed")
| Element | Rule |
|---|---|
| Page | 36 px side margins, 30 px top; title 30 px, description 15 px |
| Panels and cards | 28 px by 24 px inside; 20 to 30 px between blocks |
| Table cells | 18 px left and right, 14 px top and bottom (a custom cell template, because WPF's default one ignores padding); rows at least 54 px; header 52 px |
| Table columns | Sized to their content and header; sentence columns (Description, Issue, Remarks, Result, Details, Specifications) wrap onto several lines inside a 300 to 480 px column; wide tables scroll sideways instead of squeezing |
| Text | Body 15 px, table text 15 px, headers 14 px semibold, labels 13 to 14 px semibold, captions 13 px; nothing below 12 px |
| Inputs and buttons | 42 px high; buttons 22 px side padding and 12 px apart; filter fields 26 px apart; groups of buttons divided by a thin line |
| Dialogs | 640 px wide, 36 px inside, 20 px between fields, headed sections, 42 px buttons |
| Sidebar | 300 px wide, 14 px above and below each item, 26 px above each category title |
| Selected rows | Soft teal, also on red or yellow tinted rows |
There is no Settings screen in this system, so none was changed.

### One table per laboratory
Equipment Inventory, Equipment Monitoring, Technical Reports, Maintenance Records, Maintenance History, Laboratory Schedule and every report except the laboratory summary now show **a separate table for each laboratory** (tabs COMLAB 1 to COMLAB 4, with the number of records on each tab). The Laboratory column is hidden inside the tabs because the tab already says which laboratory it is. Users only get tabs for the laboratories they may access. Search and filters still work: the tabs fill with the matching rows, and the page jumps to the first tab that has results.

### No horizontal scrolling, and a details panel on the right
- Tables never scroll sideways: every column gets a share of the width and long text wraps onto the next line.
- Click a row and a **details panel slides in on the right** with every detail of that record (a title, the laboratory, then each field with its label). The table stays visible on the left, so you keep your place and can click another row to change the panel. The X button closes it; searching or switching tabs closes it when nothing is selected.
- To make room for the panel, each table keeps its most useful columns and the rest (for example Brand, Model, Serial Number, Specifications, Cost) appear only in the panel. CSV exports still contain every column.
- Rows use soft alternating shades (a faint tint of the navy), a faint teal tint on hover, and a stronger teal tint with semibold text for the selected row. The header stays navy with white text.
- The window opens maximized and the sidebar narrows on small screens.
