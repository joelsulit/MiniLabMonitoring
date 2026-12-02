using System.Data;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

// [OOP: Structure] SERVICE LAYER for schedules. Conflict detection is done with the C# method LaboratorySchedule.OverlapsWith;
// the database only supplies the candidate rows.
public class ScheduleService
{
    private readonly ScheduleRepository _repo = new();

    public Task<DataTable> SearchAsync(int? labId, string? day, string? section, string? subject, string? professor, bool nowOnly = false)
    {
        PermissionHelper.Require(Permission.ViewSchedules);
        if (labId != null) PermissionHelper.RequireLab(labId.Value);
        string? nowDay = nowOnly ? DateTime.Now.DayOfWeek.ToString() : null;
        TimeOnly? nowTime = nowOnly ? TimeOnly.FromDateTime(DateTime.Now) : null;
        return _repo.SearchAsync(labId, day, UiHelper.Like(section), UiHelper.Like(subject), UiHelper.Like(professor), nowDay, nowTime, Session.LabIds);
    }

    /// <summary>
    /// Returns the schedules that overlap the given one. The business rule lives in C#
    /// (LaboratorySchedule.OverlapsWith); the database only supplies the candidates. Never changes anything.
    /// </summary>
    public async Task<DataTable> FindConflictsAsync(LaboratorySchedule s)
    {
        PermissionHelper.Require(Permission.ViewSchedules);
        s.Validate();
        var sameDay = await _repo.GetSameDayAsync(s.LaboratoryId, s.DayOfWeek, s.ScheduleId == 0 ? null : s.ScheduleId);
        var lab = await new LaboratoryRepository().GetByIdAsync(s.LaboratoryId);

        var table = new DataTable();
        foreach (string column in new[] { "Laboratory", "Day", "Section", "Subject", "Professor", "Start", "End" }) table.Columns.Add(column);
        // [OOP: Methods] Each schedule OBJECT answers 'do I overlap that one?' with its own OverlapsWith method.
        foreach (var other in sameDay.Where(o => s.OverlapsWith(o)))
            table.Rows.Add(lab?.LaboratoryName ?? "", other.DayOfWeek, other.SectionName, other.SubjectCode, other.ProfessorName,
                           ValidationHelper.FormatTime(other.StartTime), ValidationHelper.FormatTime(other.EndTime));
        return table;
    }

    public Task<LaboratorySchedule?> GetAsync(int id)
    {
        PermissionHelper.Require(Permission.ViewSchedules);
        return _repo.GetByIdAsync(id);
    }

    public async Task<int> AddAsync(LaboratorySchedule s)
    {
        PermissionHelper.Require(Permission.ManageSchedules);
        PermissionHelper.RequireLab(s.LaboratoryId);
        s.Validate();
        try { return await _repo.InsertAsync(s); }
        catch (Exception ex) when (MiniLabMonitoring.Data.Sql.IsUniqueViolation(ex)) { throw new BusinessRuleException("This exact schedule already exists."); }
    }

    public async Task UpdateAsync(LaboratorySchedule s)
    {
        PermissionHelper.Require(Permission.ManageSchedules);
        PermissionHelper.RequireLab(s.LaboratoryId);
        s.Validate();
        try { await _repo.UpdateAsync(s); }
        catch (Exception ex) when (MiniLabMonitoring.Data.Sql.IsUniqueViolation(ex)) { throw new BusinessRuleException("This exact schedule already exists."); }
    }

    public async Task DeleteAsync(int id)
    {
        PermissionHelper.Require(Permission.ManageSchedules);
        var s = await _repo.GetByIdAsync(id) ?? throw new BusinessRuleException("Schedule not found.");
        await _repo.DeleteAsync(s);
    }

    public async Task MarkReviewedAsync(int id)
    {
        PermissionHelper.Require(Permission.ManageSchedules);
        var s = await _repo.GetByIdAsync(id) ?? throw new BusinessRuleException("Schedule not found.");
        await _repo.MarkReviewedAsync(id, s.LaboratoryId, Session.CurrentUser!.UserId);
    }

    public Task<List<string>> GetSectionNamesAsync() => _repo.GetSectionNamesAsync();
    public Task<List<string>> GetSubjectCodesAsync() => _repo.GetSubjectCodesAsync();
    public Task<List<string>> GetProfessorNamesAsync() => _repo.GetProfessorNamesAsync();
}
