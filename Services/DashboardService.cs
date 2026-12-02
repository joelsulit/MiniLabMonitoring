using System.Data;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

// [OOP: Structure] SERVICE LAYER for the dashboard. It asks the signed-in User object which sections it should see
// (user.GetDashboardSections(): polymorphism) and fetches only those.
public class DashboardService
{
    private readonly DashboardRepository _repo = new();

    public Task<DashboardStats> GetStatsAsync()
    {
        PermissionHelper.Require(Permission.ViewDashboard);
        return _repo.GetStatsAsync(Session.LabIds);
    }

    public Task<DataTable> GetSectionAsync(DashboardSection section)
    {
        PermissionHelper.Require(Permission.ViewDashboard);
        var user = Session.CurrentUser!;
        if (!user.GetDashboardSections().Contains(section)) throw new UnauthorizedAccessException("This block is not part of your dashboard.");
        return _repo.GetSectionAsync(section, Session.LabIds, user.UserId);
    }

    public static string TitleOf(DashboardSection s) => s switch
    {
        DashboardSection.LabStats => "Laboratory statistics",
        DashboardSection.PendingReports => "Pending technical reports",
        DashboardSection.RecentMaintenance => "Recent maintenance",
        DashboardSection.RecentActivity => "Recent system activities",
        DashboardSection.AssignedReports => "Technical reports assigned to me",
        DashboardSection.MyMaintenance => "My active repair and maintenance activities",
        DashboardSection.UnderMaintenance => "Equipment under maintenance",
        DashboardSection.NeedsAttention => "Equipment needing attention (poor, damaged or unavailable)",
        DashboardSection.MySubmittedReports => "Technical reports I submitted",
        DashboardSection.TodaySchedules => "Today's planned laboratory schedule (planned usage, not live occupancy)",
        DashboardSection.ConditionSummary => "Equipment condition summary",
        _ => s.ToString()
    };
}
