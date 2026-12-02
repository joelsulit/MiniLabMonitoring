// OOP IN THIS FILE: Inheritance (Admin IS-A User) and Polymorphism (overrides what User left open).
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

/// <summary>System Administrator: full access.</summary>
// [OOP: Inheritance] ": User" means Admin inherits every field, property and method of User
// (name, FullName, Username ...) without rewriting them. Admin only adds what is different.
public class Admin : User
{
    // [OOP: Constructor] Passes the details up to the base-class constructor with ": base(...)".
    public Admin(int userId, string username, string firstName, string? middleInitial, string lastName,
                 string? suffix, string? positionTitle, bool mustChangePassword)
        : base(userId, username, firstName, middleInitial, lastName, suffix, positionTitle, mustChangePassword) { }

    // [OOP: Polymorphism] "override" replaces the base-class version. This is the Admin's own answer.
    public override string RoleName => RoleNames.Admin;
    public override bool HasPermission(Permission permission) => true;     // an administrator may do everything
    public override string DashboardHeading => "System Dashboard";
    public override DashboardSection[] GetDashboardSections() => new[]
    {
        DashboardSection.LabStats, DashboardSection.PendingReports,
        DashboardSection.RecentMaintenance, DashboardSection.RecentActivity
    };
}
