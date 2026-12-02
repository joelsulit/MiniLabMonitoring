using System.Data;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

// [OOP: Structure] SERVICE LAYER for maintenance. Permission + laboratory checks, then the MaintenanceRecord object enforces
// its own rules (UpdateProgress, Validate); the repository saves everything in one transaction.
public class MaintenanceService
{
    private readonly MaintenanceRepository _repo = new();
    private readonly EquipmentRepository _equipment = new();
    private readonly ReportRepository _reports = new();
    private readonly UserRepository _users = new();

    public Task<DataTable> SearchAsync(string? q, int? labId, string? type, string? status, int? equipmentId = null, int? reportId = null)
    {
        PermissionHelper.Require(Permission.ViewMaintenance);
        if (labId != null) PermissionHelper.RequireLab(labId.Value);
        return _repo.SearchAsync(UiHelper.Like(q), labId, type, status, equipmentId, reportId, Session.LabIds);
    }

    public async Task<MaintenanceRecord?> GetAsync(int id)
    {
        PermissionHelper.Require(Permission.ViewMaintenance);
        var m = await _repo.GetByIdAsync(id);
        if (m != null) PermissionHelper.RequireLab(await _equipment.GetLabIdAsync(m.EquipmentId));
        return m;
    }

    public async Task<int> CreateAsync(MaintenanceRecord m, string? newCondition, string? newAvailability)
    {
        PermissionHelper.Require(Permission.ManageMaintenance);
        m.Validate();
        int labId = await _equipment.GetLabIdAsync(m.EquipmentId);
        if (labId == 0) throw new BusinessRuleException("Select the equipment.");
        PermissionHelper.RequireLab(labId);
        EquipmentStatus.RequireOptional(newCondition, newAvailability);

        if (m.ReportId != null)
        {
            var report = await _reports.GetByIdAsync(m.ReportId.Value) ?? throw new BusinessRuleException("The linked report no longer exists.");
            if (report.EquipmentId != m.EquipmentId) throw new BusinessRuleException("The linked report belongs to a different equipment.");
            if (report.IsClosed) throw new BusinessRuleException("The linked report is already closed.");
        }
        if (m.TechnicianId != null && !(await _users.GetTechnicianLookupAsync()).Any(t => t.Id == m.TechnicianId))
            throw new BusinessRuleException("Choose an active VITS officer.");

        return await _repo.InsertAsync(m, labId, newCondition, newAvailability, Session.CurrentUser!.UserId);
    }

    public async Task UpdateProgressAsync(int id, string status, string? actionTaken, string? result, decimal cost, string? newCondition, string? newAvailability)
    {
        PermissionHelper.Require(Permission.ManageMaintenance);
        var m = await _repo.GetByIdAsync(id) ?? throw new BusinessRuleException("Maintenance record not found.");
        int labId = await _equipment.GetLabIdAsync(m.EquipmentId);
        PermissionHelper.RequireLab(labId);
        EquipmentStatus.RequireOptional(newCondition, newAvailability);

        string oldStatus = m.MaintenanceStatus;
        // [OOP: Methods] The OBJECT enforces its own rules (finished records are locked, a completed job needs a result).
        m.UpdateProgress(status, actionTaken, result, cost);
        await _repo.UpdateAsync(m, labId, oldStatus, newCondition, newAvailability, Session.CurrentUser!.UserId);
    }

    public Task<List<LookupItem>> GetTechnicianLookupAsync()
    {
        PermissionHelper.Require(Permission.ManageMaintenance);
        return _users.GetTechnicianLookupAsync();
    }

    public Task<List<LookupItem>> GetOpenReportLookupAsync() => _reports.GetOpenReportLookupAsync(Session.LabIds);

}
