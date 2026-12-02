# OOP map: the instructor's guidelines, and where each one is in the code

## 1. Guidelines copied from the brief (Final Project Brief, section 04)
> **04 Apply object-oriented programming.** Use at least three meaningful C# classes beyond the automatically generated Form classes. Your design should visibly demonstrate:
> - **Encapsulation:** private fields and/or controlled properties to protect object data.
> - **Constructors and methods:** initialize objects and separate business rules from button click handlers.
> - **Inheritance or polymorphism:** use a logical base/derived class, interface, or overridden method where it makes sense; be ready to explain it.
> - **Organized structure:** avoid placing all computations, SQL queries, and business logic in one button event.

Related rules from the same brief: *"Every visible active button or menu should perform its intended action. Remove unfinished buttons or features before presentation."* and *"Previously saved records must still appear after the program is closed and opened again."* Rubric: OOP implementation = 10 points (meaningful classes, encapsulation, constructors/methods, logical inheritance or polymorphism); the 30-point individual defense lets the instructor ask any member to "demonstrate, modify, or explain" their feature.

The brief's picture: `USER INTERFACE (Views)  ->  C# OOP CLASSES (Models + Services)  ->  DATABASE (Repositories + PostgreSQL)`.

## 2. Ten-second answers (say these in the defense)
| Guideline | Best file to open | What to say |
|---|---|---|
| Encapsulation | `Models/TechnicalReport.cs` | "The fields are private and the status has no setter. The only line that changes it is inside `ChangeStatus`, so no screen can skip the rules." |
| Constructors | `Models/TechnicalReport.cs`, `MaintenanceRecord.cs` | "One constructor makes a new object with defaults; the second rebuilds it from the database and reuses the first with `: this(...)`." |
| Methods vs click handlers | `Models/LaboratorySchedule.cs` (`OverlapsWith`), then `Views/EquipmentView.xaml.cs` (`Add_Click`) | "The rule is a method of the object. The click handler only collects input and calls a service." |
| Inheritance | `Models/User.cs`, `Admin.cs`, `VitsOfficer.cs` | "Admin, VitsOfficer, TechnicalOfficer and Viewer inherit from the abstract User, so they share name and account data and only override what differs." |
| Polymorphism | `User.HasPermission` and the four overrides; `Views/MainWindow.xaml.cs` | "The menu code calls `user.HasPermission` on a plain `User`. C# runs the Admin's or the Viewer's version, so one piece of code builds a different menu per role." |
| Abstraction | `User.RoleName` (abstract), `User.Create` (factory) | "`abstract` forces every role to define its name; the factory hands back the right subclass." |
| Organized structure | `Views/` then `Services/` then `Repositories/` | "Views never contain SQL. Services hold rules and permission checks. Only repositories write SQL, and they use parameters." |

Classes beyond the forms (brief minimum is 3): `User` (+4 subclasses), `Equipment`, `EquipmentStatus`, `Laboratory`, `LaboratorySchedule`, `Section`, `TechnicalReport`, `MaintenanceRecord`, `BusinessRuleException`, plus the services and repositories.




## 3. Every OOP tag in the code (generated from the source: search for `[OOP:` in Visual Studio)

### Encapsulation (22)

- `Helpers/Session.cs:5`: The signed-in user is kept in a static class with a PRIVATE setter: only SignIn/SignOut can change it.
- `Models/Equipment.cs:8`: Private fields: the values are protected inside the object.
- `Models/Equipment.cs:18`: The setter cleans the value (trim, UPPER CASE) and refuses an empty tag,
- `Models/Equipment.cs:32`: A negative cost is impossible: the setter throws before the value is stored.
- `Models/EquipmentStatus.cs:27`: Private fields: only the validated properties below can change them.
- `Models/Laboratory.cs:8`: Private fields behind controlled properties.
- `Models/LaboratorySchedule.cs:11`: Private fields; the properties below validate before storing.
- `Models/LaboratorySchedule.cs:23`: A day that is not Monday..Sunday is rejected the moment it is assigned.
- `Models/Lookups.cs:5`: A "record" is an immutable data holder: once created, its values cannot be changed.
- `Models/MaintenanceRecord.cs:21`: Private fields behind validating properties.
- `Models/MaintenanceRecord.cs:54`: Values that must never be changed from outside have a private setter.
- `Models/MaintenanceRecord.cs:70`: "private set": outside code cannot write record.MaintenanceStatus = "Completed";
- `Models/TechnicalReport.cs:21`: Private fields: the data is hidden inside the object.
- `Models/TechnicalReport.cs:55`: "private set": anyone may READ these values, but only code inside this class may change them.
- `Models/TechnicalReport.cs:65`: Status has a getter ONLY. There is no way to write "report.Status = ..." from outside.
- `Models/TechnicalReport.cs:69`: Controlled properties: the setter checks the value before storing it.
- `Models/User.cs:38`: The fields are PRIVATE: no other class can read or change them directly.
- `Models/User.cs:63`: Read-only property (no setter): outside code can see the id but can never change it.
- `Models/User.cs:66`: Controlled properties: "set" validates the value before storing it, so an
- `Models/VitsOfficer.cs:10`: Private, static, read-only: the allowed actions cannot be changed from outside.
- `Views/FormDialog.cs:12`: Describes one input field. Properties are init-only (set once when created, never changed afterwards).
- `Views/LabTables.cs:13`: The tabs, grids, filtering and the details panel are private. A page only calls Bind(table) and asks for the s

### Constructor (11)

- `Models/Admin.cs:11`: Passes the details up to the base-class constructor with ": base(...)".
- `Models/Equipment.cs:13`: No parameters on purpose: the "Register equipment" form and the repository fill the
- `Models/Laboratory.cs:18`: Overload #1: an empty laboratory for the "Add laboratory" form.
- `Models/Laboratory.cs:21`: Overload #2: a fully initialized laboratory (used when loading from the database).
- `Models/MaintenanceRecord.cs:27`: #1: creates a NEW maintenance record. The type and status are checked against the
- `Models/MaintenanceRecord.cs:38`: #2 (overload): rebuilds a record loaded from the database; reuses #1 with ": this(...)".
- `Models/TechnicalReport.cs:27`: #1: creates a NEW report. It always starts as "Pending" and gets its submit time,
- `Models/TechnicalReport.cs:38`: #2 (constructor overloading): rebuilds a report that already exists in the database.
- `Models/User.cs:48`: Initializes a new object. It is "protected", so only the subclasses can call it
- `Views/MaintenanceView.xaml.cs:89`: Builds and validates a new MaintenanceRecord; the rules run inside the class, not in this click handler.
- `Views/TechnicalReportView.xaml.cs:76`: The 'new report' constructor builds and validates the object. Then the click handler only calls the service.

### Methods (15)

- `Models/EquipmentStatus.cs:12`: A shared business rule: both values must be known options. One method, used by
- `Models/LaboratorySchedule.cs:30`: The object checks its own consistency.
- `Models/LaboratorySchedule.cs:37`: The schedule conflict rule is written in C# (not hidden in SQL): one schedule object
- `Models/Lookups.cs:20`: A static factory method: turns raw text into a ready-to-use Section object.
- `Models/MaintenanceRecord.cs:89`: A business rule owned by the object it protects.
- `Models/MaintenanceRecord.cs:96`: The only way to move a maintenance job forward. A finished job is locked.
- `Models/TechnicalReport.cs:79`: A method is the only door through which these two values can be set.
- `Models/TechnicalReport.cs:86`: A business rule inside the object that owns the data: a closed report cannot get a technician.
- `Models/TechnicalReport.cs:94`: "static": belongs to the class, not to one report, so the screen can ask
- `Models/TechnicalReport.cs:104`: The report's main business method. ALL the workflow rules are here, in one place,
- `Models/User.cs:76`: A calculated property: the OFFICIAL POSITION to show on screen (e.g. "VITS President"); when no
- `Models/User.cs:80`: A "calculated" property: builds the display name from the separate parts.
- `Services/MaintenanceService.cs:62`: The OBJECT enforces its own rules (finished records are locked, a completed job needs a result).
- `Services/ReportService.cs:61`: The OBJECT enforces its own workflow: illegal moves throw a BusinessRuleException from inside TechnicalReport.
- `Services/ScheduleService.cs:36`: Each schedule OBJECT answers 'do I overlap that one?' with its own OverlapsWith method.

### Inheritance (9)

- `App.xaml.cs:11`: App inherits from WPF's Application. OnStartup is OVERRIDDEN to run our own start-up steps
- `Helpers/ValidationHelper.cs:7`: Our own exception type inherits from the built-in Exception. Because it is a separate type,
- `Models/Admin.cs:7`: ": User" means Admin inherits every field, property and method of User
- `Models/TechnicalOfficer.cs:7`: TechnicalOfficer reuses User and overrides only what differs.
- `Models/Viewer.cs:7`: Viewer reuses User. Its permission set contains no "Manage..." or "Submit..." item at all,
- `Models/VitsOfficer.cs:7`: VitsOfficer reuses everything in User and only defines what makes a VITS officer different.
- `Views/FormDialog.cs:61`: FormDialog inherits from WPF's Window, so it gets all window behaviour for free and only adds
- `Views/LabTables.cs:12`: LabTables inherits from WPF's UserControl, so it behaves like any other control and can be dropped into a page
- `Views/LoginWindow.xaml.cs:7`: Every screen inherits from a WPF base class (Window or UserControl).

### Polymorphism (10)

- `Helpers/Session.cs:6`: CurrentUser is typed as the base class User, but holds an Admin, VitsOfficer, TechnicalOfficer or Viewer.
- `Models/Admin.cs:16`: "override" replaces the base-class version. This is the Admin's own answer.
- `Models/Lookups.cs:8`: "override" replaces object.ToString(), so a ComboBox can show Text for any item.
- `Models/TechnicalOfficer.cs:23`: Only this subclass overrides this one: the base class says "false",
- `Models/User.cs:92`: "virtual" member: has a safe default (nobody may do anything) that each subclass
- `Models/Viewer.cs:21`: Same members, overridden again with this role's own answers.
- `Models/VitsOfficer.cs:23`: Same method name as Admin.HasPermission, different answer.
- `Services/AuthenticationService.cs:57`: The factory returns an Admin, VitsOfficer, TechnicalOfficer or Viewer, but we hold it in a plain 'User' variab
- `Views/DashboardView.xaml.cs:44`: GetDashboardSections() is overridden in every User subclass: same call, different dashboard per role.
- `Views/MainWindow.xaml.cs:41`: GetNavigation calls user.HasPermission(...) on the signed-in User. An Admin, a VitsOfficer and a Viewer

### Abstraction (13)

- `Data/DatabaseConnection.cs:6`: Hides how connections and transactions are opened: repositories just call OpenAsync / InTransactionAsync.
- `Data/Sql.cs:7`: Small helper methods (TableAsync, ExecAsync, ScalarAsync) so repositories stay short and every query is parame
- `Helpers/PasswordHelper.cs:5`: Hides BCrypt behind Hash/Verify: the rest of the program never handles hashing details.
- `Helpers/UiHelper.cs:104`: Hides the DataGrid details (hide the id column, bind a table, read the selected row) from every view.
- `Helpers/ValidationHelper.cs:15`: Reusable input rules (required text, passwords, times, money) so models and services do not repeat them.
- `Models/User.cs:34`: "abstract" means this class cannot be created with "new User(...)".
- `Models/User.cs:89`: "abstract" member: NO body here. Every subclass is FORCED to provide one.
- `Models/User.cs:102`: A FACTORY method: callers say which role they need and get the correct subclass back
- `Repositories/ActivityLogRepository.cs:10`: Callers just say LogAsync("EQUIPMENT_REGISTERED", ...) and never see the INSERT statement.
- `Repositories/UserRepository.cs:12`: The services ask for 'the user named X' and do not know which tables or columns hold it.
- `Views/FormDialog.cs:13`: Static factory methods (Text, Combo, Date ...) hide how each kind of field is described.
- `Views/FormDialog.cs:52`: Extension methods that read typed values (string, int, bool, date) out of the form result.
- `Views/LabTables.cs:14`: One reusable component replaces six copies of "one big table": it splits any table by its Laboratory

### Structure (40)

- `Data/DatabaseConnection.cs:7`: Database plumbing lives here, in one place, instead of being repeated in every class.
- `Data/DatabaseInitializer.cs:5`: Start-up check only: can we reach the database, and do the tables exist?
- `Helpers/PermissionHelper.cs:19`: ONE central place for permission checks. Services call Require(...); it asks the User object
- `Helpers/UiHelper.cs:14`: Shared screen helpers: message boxes and safe async calls that turn exceptions into friendly messages.
- `Repositories/ActivityLogRepository.cs:9`: REPOSITORY LAYER: the only place that writes SQL for the activity log. No business rules here.
- `Repositories/DashboardRepository.cs:12`: REPOSITORY LAYER: the read-only queries behind the dashboard cards and tables.
- `Repositories/EquipmentRepository.cs:8`: REPOSITORY LAYER: all SQL for equipment and its status history.
- `Repositories/LaboratoryRepository.cs:8`: REPOSITORY LAYER: all SQL for laboratories. Transactions group the data change with its log entry.
- `Repositories/MaintenanceRepository.cs:8`: REPOSITORY LAYER: all SQL for maintenance. InsertAsync is one transaction that saves the record,
- `Repositories/ReportRepository.cs:8`: REPOSITORY LAYER: all SQL for technical reports. It rebuilds TechnicalReport objects with the
- `Repositories/ReportingRepository.cs:12`: REPOSITORY LAYER: the SQL behind the 7 reports. No rules, only queries.
- `Repositories/ScheduleRepository.cs:9`: REPOSITORY LAYER: all SQL for laboratory schedules. It returns model objects (LaboratorySchedule);
- `Repositories/UserRepository.cs:11`: REPOSITORY LAYER: all SQL for users, roles and laboratory access. Parameterized queries only (no string-built 
- `Services/ActivityLogService.cs:7`: SERVICE LAYER: only an administrator may read the activity log (permission check), then it delegates to the re
- `Services/AuthenticationService.cs:10`: SERVICE LAYER. LoginWindow only passes the typed text here; the sign-in rules live in this class:
- `Services/DashboardService.cs:8`: SERVICE LAYER for the dashboard. It asks the signed-in User object which sections it should see
- `Services/EquipmentService.cs:8`: SERVICE LAYER for equipment. Rules here: asset tags must be unique, equipment with history cannot be deleted,
- `Services/LaboratoryService.cs:8`: SERVICE LAYER for laboratories: permission checks + rules (unique names, moving equipment between laboratories
- `Services/MaintenanceService.cs:8`: SERVICE LAYER for maintenance. Permission + laboratory checks, then the MaintenanceRecord object enforces
- `Services/ReportGeneratorService.cs:8`: SERVICE LAYER for the 7 printable reports: permission check, date validation, then the repository runs the que
- `Services/ReportService.cs:9`: SERVICE LAYER for technical reports. It checks permissions and laboratory access, loads the TechnicalReport ob
- `Services/ScheduleService.cs:8`: SERVICE LAYER for schedules. Conflict detection is done with the C# method LaboratorySchedule.OverlapsWith;
- `Services/UserService.cs:11`: SERVICE LAYER for user management. Every public method starts with a permission check,
- `Views/ActivityLogView.xaml.cs:8`: UI ONLY: filters and shows the log returned by ActivityLogService.
- `Views/DashboardView.xaml.cs:9`: UI ONLY: asks DashboardService for the numbers and tables and draws them.
- `Views/EquipmentDetailsWindow.xaml.cs:7`: UI ONLY: read-only details and history.
- `Views/EquipmentView.xaml.cs:9`: UI ONLY: builds an Equipment object from the form and calls EquipmentService. No SQL, no rules.
- `Views/EquipmentView.xaml.cs:115`: Thin click handler: collect input -> build an Equipment object -> call the service. No SQL and no rules here.
- `Views/LaboratoryDetailsWindow.xaml.cs:7`: UI ONLY: shows four read-only lists by calling four services.
- `Views/LaboratoryScheduleView.xaml.cs:11`: UI ONLY: collects the schedule form, shows the conflict warning the service returns, and asks the administrato
- `Views/LaboratoryScheduleView.xaml.cs:101`: The view does NOT decide what a conflict is. It asks the service (which uses LaboratorySchedule.OverlapsWith)
- `Views/LaboratoryView.xaml.cs:10`: UI ONLY: each click handler collects input, builds a Laboratory object, and calls LaboratoryService.
- `Views/LoginWindow.xaml.cs:8`: UI ONLY: reads the typed text, calls AuthenticationService, shows the result. No password logic here.
- `Views/MainWindow.xaml.cs:10`: The shell: builds the sidebar from what the signed-in User object may do, and opens the right view. No busines
- `Views/MaintenanceView.xaml.cs:9`: UI ONLY: creates a MaintenanceRecord object and calls MaintenanceService; the rules live in MaintenanceRecord.
- `Views/MonitoringView.xaml.cs:10`: UI ONLY: collects the new condition/availability and calls EquipmentService.UpdateStatusAsync.
- `Views/ReportDetailsWindow.xaml.cs:8`: UI ONLY: read-only report details, history and attachments.
- `Views/ReportsView.xaml.cs:17`: UI ONLY: picks a report type and filters, calls ReportGeneratorService, shows and exports the result.
- `Views/TechnicalReportView.xaml.cs:10`: UI ONLY: creates a TechnicalReport object, calls ReportService; the workflow rules live in the TechnicalReport
- `Views/UserManagementView.xaml.cs:9`: UI ONLY: forms for accounts; the rules (last administrator, no self-deactivation) are in UserService.
