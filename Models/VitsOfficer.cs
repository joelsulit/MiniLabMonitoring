// OOP IN THIS FILE: Inheritance (VitsOfficer IS-A User) and Polymorphism (a different permission set than Admin).
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

/// <summary>VITS officer: reviews reports, inspects and repairs equipment, records maintenance. The official position (VITS President, VITS Secretary, ...) is stored in User.PositionTitle.</summary>
// [OOP: Inheritance] VitsOfficer reuses everything in User and only defines what makes a VITS officer different.
public class VitsOfficer : User
{
    // [OOP: Encapsulation] Private, static, read-only: the allowed actions cannot be changed from outside.
    private static readonly HashSet<Permission> Allowed = new()
    {
        Permission.ViewDashboard, Permission.ViewLaboratories,
        Permission.ViewEquipment, Permission.UpdateEquipmentStatus,
        Permission.ViewReports, Permission.ManageReports,
        Permission.ViewMaintenance, Permission.ManageMaintenance
    };

    public VitsOfficer(int userId, string username, string firstName, string? middleInitial, string lastName,
                      string? suffix, string? positionTitle, bool mustChangePassword)
        : base(userId, username, firstName, middleInitial, lastName, suffix, positionTitle, mustChangePassword) { }

    // [OOP: Polymorphism] Same method name as Admin.HasPermission, different answer.
    public override string RoleName => RoleNames.VitsOfficer;
    public override bool HasPermission(Permission permission) => Allowed.Contains(permission);
    public override string DashboardHeading => "VITS Dashboard";
    public override DashboardSection[] GetDashboardSections() => new[]
    {
        DashboardSection.AssignedReports, DashboardSection.UnderMaintenance, DashboardSection.MyMaintenance
    };
}
