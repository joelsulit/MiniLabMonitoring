using System.Data;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

// [OOP: Structure] SERVICE LAYER for laboratories: permission checks + rules (unique names, moving equipment between laboratories).
public class LaboratoryService
{
    private readonly LaboratoryRepository _repo = new();
    private readonly EquipmentRepository _equipment = new();

    public Task<DataTable> GetLaboratoriesAsync()
    {
        PermissionHelper.Require(Permission.ViewLaboratories);
        return _repo.GetAllAsync(Session.LabIds);
    }

    public Task<List<LookupItem>> GetLookupAsync() => _repo.GetLookupAsync(Session.LabIds);

    /// <summary>All laboratories, for administrator forms (user access, schedules, equipment placement).</summary>
    public Task<List<LookupItem>> GetAllLookupAsync()
    {
        PermissionHelper.Require(Permission.ManageLaboratories);
        return _repo.GetLookupAsync(null);
    }

    public async Task<Laboratory?> GetAsync(int id)
    {
        PermissionHelper.Require(Permission.ViewLaboratories);
        PermissionHelper.RequireLab(id);
        return await _repo.GetByIdAsync(id);
    }

    public async Task<int> AddAsync(Laboratory lab)
    {
        PermissionHelper.Require(Permission.ManageLaboratories);
        try { return await _repo.InsertAsync(lab); }
        catch (Exception ex) when (MiniLabMonitoring.Data.Sql.IsUniqueViolation(ex)) { throw new BusinessRuleException("A laboratory with that name already exists."); }
    }

    public async Task UpdateAsync(Laboratory lab)
    {
        PermissionHelper.Require(Permission.ManageLaboratories);
        try { await _repo.UpdateAsync(lab); }
        catch (Exception ex) when (MiniLabMonitoring.Data.Sql.IsUniqueViolation(ex)) { throw new BusinessRuleException("A laboratory with that name already exists."); }
    }

    public async Task AssignEquipmentAsync(int equipmentId, int toLabId)
    {
        PermissionHelper.Require(Permission.ManageLaboratories);
        var eq = await _equipment.GetByIdAsync(equipmentId) ?? throw new BusinessRuleException("Equipment not found.");
        if (eq.LaboratoryId == toLabId) throw new BusinessRuleException("The equipment is already assigned to that laboratory.");
        await _repo.AssignEquipmentAsync(equipmentId, eq.LaboratoryId, toLabId, eq.AssetTag);
    }
}
