// OOP IN THIS FILE: Inheritance (Viewer IS-A User) and Polymorphism (read-only permission set).
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

/// <summary>Viewer: strictly read-only.</summary>
// [OOP: Inheritance] Viewer reuses User. Its permission set contains no "Manage..." or "Submit..." item at all,
// so every service that calls Require(...) refuses it automatically.
public class Viewer : User
{
    private static readonly HashSet<Permission> Allowed = new()
    {
        Permission.ViewDashboard, Permission.ViewLaboratories, Permission.ViewSchedules,
        Permission.ViewEquipment, Permission.ViewReports, Permission.ViewMaintenance
    };

    public Viewer(int userId, string username, string firstName, string? middleInitial, string lastName,
                  string? suffix, string? positionTitle, bool mustChangePassword)
        : base(userId, username, firstName, middleInitial, lastName, suffix, positionTitle, mustChangePassword) { }

    // [OOP: Polymorphism] Same members, overridden again with this role's own answers.
    public override string RoleName => RoleNames.Viewer;
    public override bool HasPermission(Permission permission) => Allowed.Contains(permission);
    public override string DashboardHeading => "Dashboard (read-only)";
    public override DashboardSection[] GetDashboardSections() => new[]
    {
        DashboardSection.ConditionSummary, DashboardSection.TodaySchedules, DashboardSection.LabStats
    };
}
