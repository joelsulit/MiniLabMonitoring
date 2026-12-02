using MiniLabMonitoring.Models;

namespace MiniLabMonitoring.Helpers;

public enum Permission
{
    ViewDashboard,
    ViewLaboratories, ManageLaboratories,
    ViewSchedules, ManageSchedules,
    ViewEquipment, ManageEquipment, UpdateEquipmentStatus,
    SubmitReports, ViewReports, ManageReports,
    ViewMaintenance, ManageMaintenance,
    GenerateReports,
    ManageUsers, ViewActivityLogs
}

public record NavItem(string Key, string Title, string Group, Permission Required);

// [OOP: Structure] ONE central place for permission checks. Services call Require(...); it asks the User object
// (user.HasPermission: polymorphism) whether the action is allowed, so no screen needs its own role checks.
/// <summary>
/// Central place for permission checks. Services call Require(...) so the rules are enforced
/// even if someone reaches a screen another way; hiding buttons is only a convenience.
/// </summary>
public static class PermissionHelper
{
    private static readonly NavItem[] AllItems =
    {
        new("dashboard",       "Dashboard",           "",                    Permission.ViewDashboard),
        new("labs",            "Laboratory List",     "LABORATORY",          Permission.ViewLaboratories),
        new("schedule",        "Laboratory Schedule", "LABORATORY",          Permission.ViewSchedules),
        new("equipment",       "Equipment Inventory", "EQUIPMENT",           Permission.ViewEquipment),
        new("monitoring",      "Equipment Monitoring","EQUIPMENT",           Permission.ViewEquipment),
        new("reports",         "Technical Reports",   "TECHNICAL REPORTING", Permission.ViewReports),
        new("maintenance",     "Maintenance Records", "MAINTENANCE",         Permission.ViewMaintenance),
        new("history",         "Maintenance History", "MAINTENANCE",         Permission.ViewMaintenance),
        new("rep_equipment",   "Equipment Reports",   "REPORTS",             Permission.GenerateReports),
        new("rep_maintenance", "Maintenance Reports", "REPORTS",             Permission.GenerateReports),
        new("rep_schedule",    "Schedule Reports",    "REPORTS",             Permission.GenerateReports),
        new("users",           "User Management",     "ADMINISTRATION",      Permission.ManageUsers),
        new("logs",            "Activity Logs",       "ADMINISTRATION",      Permission.ViewActivityLogs),
    };

    public static IEnumerable<NavItem> GetNavigation(User user) => AllItems.Where(i => user.HasPermission(i.Required));

    public static bool CanNavigate(User user, string key) => GetNavigation(user).Any(i => i.Key == key);

    public static void Require(Permission permission)
    {
        var user = Session.CurrentUser ?? throw new UnauthorizedAccessException("Please sign in first.");
        if (!user.HasPermission(permission))
            throw new UnauthorizedAccessException($"Your role ({user.RoleName}) is not allowed to do this.");
    }

    public static void RequireLab(int laboratoryId)
    {
        if (!Session.CanAccessLab(laboratoryId))
            throw new UnauthorizedAccessException("You do not have access to this laboratory.");
    }
}
