using System.Data;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

// [OOP: Structure] SERVICE LAYER for the 7 printable reports: permission check, date validation, then the repository runs the query.
public class ReportGeneratorService
{
    private readonly ReportingRepository _repo = new();

    public async Task<DataTable> GenerateAsync(ReportType type, int? labId, string? status, DateOnly? fromDate, DateOnly? to)
    {
        PermissionHelper.Require(Permission.GenerateReports);
        if (labId != null) PermissionHelper.RequireLab(labId.Value);
        if (fromDate != null && to != null && to < fromDate) throw new BusinessRuleException("The end date must not be before the start date.");
        var table = await _repo.GenerateAsync(type, labId, status, fromDate, to, Session.LabIds);
        await ActivityLogRepository.LogAsync("REPORT_GENERATED", details: $"{type}: {table.Rows.Count} row(s)");
        return table;
    }

    /// <summary>The "status" filter means something different for each report.</summary>
    public static string[] GetStatusOptions(ReportType type) => type switch
    {
        ReportType.EquipmentInventory or ReportType.EquipmentAvailability => EquipmentStatus.Availabilities,
        ReportType.EquipmentCondition => EquipmentStatus.Conditions,
        ReportType.TechnicalIssues => TechnicalReport.Statuses,
        ReportType.MaintenanceHistory => MaintenanceRecord.Statuses,
        ReportType.LaboratorySchedule => LaboratorySchedule.Days,
        _ => Array.Empty<string>()
    };

    public static bool UsesDates(ReportType type) =>
        type is not (ReportType.LaboratorySummary or ReportType.LaboratorySchedule);
}
