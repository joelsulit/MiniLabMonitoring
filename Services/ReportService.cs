using System.Data;
using MiniLabMonitoring.Configuration;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

// [OOP: Structure] SERVICE LAYER for technical reports. It checks permissions and laboratory access, loads the TechnicalReport object,
// then lets the OBJECT enforce its own workflow (ChangeStatus, AssignTo) before the repository saves the result.
/// <summary>Technical reports: submit, review, assign a technician, change status. History is kept in the activity log.</summary>
public class ReportService
{
    private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".bmp" };
    private const long MaxAttachmentBytes = 5 * 1024 * 1024;

    private readonly ReportRepository _repo = new();
    private readonly MaintenanceRepository _maintenance = new();
    private readonly EquipmentRepository _equipment = new();
    private readonly UserRepository _users = new();
    private readonly ActivityLogRepository _logs = new();

    public Task<DataTable> SearchAsync(string? q, string? status, string? priority, int? labId, int? equipmentId = null)
    {
        PermissionHelper.Require(Permission.ViewReports);
        if (labId != null) PermissionHelper.RequireLab(labId.Value);
        var user = Session.CurrentUser!;
        int? ownerId = user.SeesOnlyOwnReports ? user.UserId : null;   // technical officers track their own submissions
        return _repo.SearchAsync(UiHelper.Like(q), status, priority, labId, equipmentId, ownerId, Session.LabIds);
    }

    public async Task<DataTable> GetDetailAsync(int id)
    {
        await LoadAsync(id);
        return await _repo.GetDetailAsync(id);
    }

    public async Task<int> SubmitAsync(TechnicalReport report, string? photoPath)
    {
        PermissionHelper.Require(Permission.SubmitReports);
        var user = Session.CurrentUser!;
        var equipment = await _equipment.GetByIdAsync(report.EquipmentId) ?? throw new BusinessRuleException("Select the affected equipment.");
        PermissionHelper.RequireLab(equipment.LaboratoryId);       // the laboratory comes from the equipment, automatically
        report.MarkSubmittedBy(user.UserId, equipment.LaboratoryId);

        string? photoFile = null;
        if (!string.IsNullOrWhiteSpace(photoPath)) photoFile = ValidatePhoto(photoPath);

        int id = await _repo.InsertAsync(report);
        if (photoFile != null) await SaveAttachmentAsync(id, photoFile, user.UserId);
        return id;
    }

    public async Task ChangeStatusAsync(int reportId, string newStatus, string? notes)
    {
        PermissionHelper.Require(Permission.ManageReports);
        var report = await LoadAsync(reportId);
        string oldStatus = report.Status;
        bool hasCompletedWork = newStatus == "Resolved" && await _maintenance.CountCompletedForReportAsync(reportId) > 0;

        // [OOP: Methods] The OBJECT enforces its own workflow: illegal moves throw a BusinessRuleException from inside TechnicalReport.
        report.ChangeStatus(newStatus, notes, hasCompletedWork);
        await _repo.ChangeStatusAsync(reportId, report.LaboratoryId, oldStatus, report.Status,
                                      ValidationHelper.Optional(notes, "Notes", 2000));
    }

    public async Task AssignTechnicianAsync(int reportId, int technicianId)
    {
        PermissionHelper.Require(Permission.ManageReports);
        var report = await LoadAsync(reportId);
        var technicians = await _users.GetTechnicianLookupAsync();
        var tech = technicians.FirstOrDefault(t => t.Id == technicianId) ?? throw new BusinessRuleException("Choose an active VITS officer.");
        report.AssignTo(technicianId);
        await _repo.AssignTechnicianAsync(reportId, report.LaboratoryId, technicianId, tech.Text);
    }

    public async Task<DataTable> GetHistoryAsync(int reportId)
    {
        await LoadAsync(reportId);
        return await _logs.GetHistoryAsync("technical_report", reportId);
    }

    public async Task<DataTable> GetAttachmentsAsync(int reportId)
    {
        await LoadAsync(reportId);
        return await _repo.GetAttachmentsAsync(reportId);
    }

    public async Task<string?> GetAttachmentPathAsync(int attachmentId)
    {
        PermissionHelper.Require(Permission.ViewReports);
        return await _repo.GetAttachmentPathAsync(attachmentId);
    }

    public Task<List<LookupItem>> GetTechnicianLookupAsync()
    {
        PermissionHelper.Require(Permission.ManageReports);
        return _users.GetTechnicianLookupAsync();
    }

    public Task<List<LookupItem>> GetOpenReportLookupAsync()
    {
        PermissionHelper.Require(Permission.ViewReports);
        return _repo.GetOpenReportLookupAsync(Session.LabIds);
    }

    private async Task<TechnicalReport> LoadAsync(int id)
    {
        PermissionHelper.Require(Permission.ViewReports);
        var report = await _repo.GetByIdAsync(id) ?? throw new BusinessRuleException("Report not found.");
        PermissionHelper.RequireLab(report.LaboratoryId);
        var user = Session.CurrentUser!;
        if (user.SeesOnlyOwnReports && report.ReportedBy != user.UserId)
            throw new UnauthorizedAccessException("You can only open reports that you submitted.");
        return report;
    }

    private static string ValidatePhoto(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new BusinessRuleException("The selected photo could not be found.");
        if (!ImageExtensions.Contains(info.Extension.ToLowerInvariant())) throw new BusinessRuleException("Only image files (jpg, png, gif, bmp) can be attached.");
        if (info.Length > MaxAttachmentBytes) throw new BusinessRuleException("The photo is larger than 5 MB.");
        return path;
    }

    private async Task SaveAttachmentAsync(int reportId, string sourcePath, int userId)
    {
        Directory.CreateDirectory(AppSettings.AttachmentFolder);
        string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        string target = Path.Combine(AppSettings.AttachmentFolder, $"{reportId}_{Guid.NewGuid():N}{ext}");
        File.Copy(sourcePath, target);
        await _repo.AddAttachmentAsync(reportId, Path.GetFileName(sourcePath), target, $"image/{ext.TrimStart('.')}", userId);
    }
}
