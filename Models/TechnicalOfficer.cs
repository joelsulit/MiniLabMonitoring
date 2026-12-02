// OOP IN THIS FILE: Inheritance (TechnicalOfficer IS-A User) and Polymorphism (also overrides SeesOnlyOwnReports).
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

/// <summary>Technical Officer (for example the Section Technical Officer): monitors equipment and submits technical reports.</summary>
// [OOP: Inheritance] TechnicalOfficer reuses User and overrides only what differs.
public class TechnicalOfficer : User
{
    private static readonly HashSet<Permission> Allowed = new()
    {
        Permission.ViewDashboard, Permission.ViewLaboratories, Permission.ViewSchedules,
        Permission.ViewEquipment, Permission.SubmitReports, Permission.ViewReports, Permission.ViewMaintenance
    };

    public TechnicalOfficer(int userId, string username, string firstName, string? middleInitial, string lastName,
                           string? suffix, string? positionTitle, bool mustChangePassword)
        : base(userId, username, firstName, middleInitial, lastName, suffix, positionTitle, mustChangePassword) { }

    public override string RoleName => RoleNames.TechnicalOfficer;
    public override bool HasPermission(Permission permission) => Allowed.Contains(permission);

    // [OOP: Polymorphism] Only this subclass overrides this one: the base class says "false",
    // technical officers say "true", so ReportService filters their report list without checking the role name.
    public override bool SeesOnlyOwnReports => true;

    public override string DashboardHeading => "Technical Officer Dashboard";
    public override DashboardSection[] GetDashboardSections() => new[]
    {
        DashboardSection.NeedsAttention, DashboardSection.MySubmittedReports, DashboardSection.LabStats
    };
}
