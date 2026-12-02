using System.Data;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

// [OOP: Structure] SERVICE LAYER for equipment. Rules here: asset tags must be unique, equipment with history cannot be deleted,
// status values must be valid. The Equipment and EquipmentStatus model classes carry the validation; the repository does the SQL.
public class EquipmentService
{
    private readonly EquipmentRepository _repo = new();

    public Task<DataTable> SearchAsync(string? q, int? categoryId, int? labId, string? condition = null, string? availability = null)
    {
        PermissionHelper.Require(Permission.ViewEquipment);
        if (labId != null) PermissionHelper.RequireLab(labId.Value);
        return _repo.SearchAsync(UiHelper.Like(q), categoryId, labId, condition, availability, Session.LabIds);
    }

    public async Task<DataTable> GetDetailAsync(int id)
    {
        PermissionHelper.Require(Permission.ViewEquipment);
        PermissionHelper.RequireLab(await _repo.GetLabIdAsync(id));
        return await _repo.GetDetailAsync(id);
    }

    public async Task<Equipment?> GetAsync(int id)
    {
        PermissionHelper.Require(Permission.ViewEquipment);
        var eq = await _repo.GetByIdAsync(id);
        if (eq != null) PermissionHelper.RequireLab(eq.LaboratoryId);
        return eq;
    }

    public async Task<int> AddAsync(Equipment e, string condition, string availability, string? statusRemarks)
    {
        PermissionHelper.Require(Permission.ManageEquipment);
        PermissionHelper.RequireLab(e.LaboratoryId);
        EquipmentStatus.Require(condition, availability);
        if (await _repo.AssetTagExistsAsync(e.AssetTag, 0)) throw new BusinessRuleException($"Asset tag {e.AssetTag} is already registered.");
        try { return await _repo.InsertAsync(e, condition, availability, statusRemarks, Session.CurrentUser!.UserId); }
        catch (Exception ex) when (MiniLabMonitoring.Data.Sql.IsUniqueViolation(ex)) { throw new BusinessRuleException("The asset tag or serial number is already registered."); }
    }

    public async Task UpdateAsync(Equipment e)
    {
        PermissionHelper.Require(Permission.ManageEquipment);
        PermissionHelper.RequireLab(e.LaboratoryId);
        if (await _repo.AssetTagExistsAsync(e.AssetTag, e.EquipmentId)) throw new BusinessRuleException($"Asset tag {e.AssetTag} belongs to another equipment.");
        try { await _repo.UpdateAsync(e); }
        catch (Exception ex) when (MiniLabMonitoring.Data.Sql.IsUniqueViolation(ex)) { throw new BusinessRuleException("The asset tag or serial number is already registered."); }
    }

    public async Task DeleteAsync(int id)
    {
        PermissionHelper.Require(Permission.ManageEquipment);
        var eq = await _repo.GetByIdAsync(id) ?? throw new BusinessRuleException("Equipment not found.");
        PermissionHelper.RequireLab(eq.LaboratoryId);
        var (reports, maintenance) = await _repo.CountDependenciesAsync(id);
        if (reports > 0 || maintenance > 0)
            throw new BusinessRuleException($"{eq.AssetTag} cannot be deleted: it has {reports} technical report(s) and {maintenance} maintenance record(s). " +
                                            "Set its availability to Unavailable instead, so the history is kept.");
        try { await _repo.DeleteAsync(eq); }
        catch (Exception ex) when (MiniLabMonitoring.Data.Sql.IsForeignKeyViolation(ex)) { throw new BusinessRuleException("This equipment is still referenced by other records."); }
    }

    public async Task UpdateStatusAsync(int id, string condition, string availability, string? remarks)
    {
        PermissionHelper.Require(Permission.UpdateEquipmentStatus);
        EquipmentStatus.Require(condition, availability);
        int labId = await _repo.GetLabIdAsync(id);
        if (labId == 0) throw new BusinessRuleException("Equipment not found.");
        PermissionHelper.RequireLab(labId);
        await _repo.UpdateStatusAsync(id, labId, condition, availability,
            ValidationHelper.Optional(remarks, "Remarks", 500), Session.CurrentUser!.UserId);
    }

    public async Task<DataTable> GetStatusHistoryAsync(int id)
    {
        PermissionHelper.Require(Permission.ViewEquipment);
        PermissionHelper.RequireLab(await _repo.GetLabIdAsync(id));
        return await _repo.GetStatusHistoryAsync(id);
    }

    public Task<List<LookupItem>> GetCategoriesAsync() => _repo.GetCategoriesAsync();

    public async Task AddCategoryAsync(string name, string? description)
    {
        PermissionHelper.Require(Permission.ManageEquipment);
        try { await _repo.AddCategoryAsync(ValidationHelper.Required(name, "Category name", 60), ValidationHelper.Optional(description, "Description", 255)); }
        catch (Exception ex) when (MiniLabMonitoring.Data.Sql.IsUniqueViolation(ex)) { throw new BusinessRuleException("That category already exists."); }
    }

    public Task<List<LookupItem>> GetEquipmentLookupAsync(int? excludeLabId = null)
    {
        PermissionHelper.Require(Permission.ViewEquipment);
        return _repo.GetEquipmentLookupAsync(Session.LabIds, excludeLabId);
    }

}
