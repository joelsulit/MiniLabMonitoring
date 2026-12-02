// ======================================================================================================
//  OOP CONCEPTS DEMONSTRATED IN THIS FILE (Final Project Guidelines, section 04)
//    Encapsulation .. private setters; progress is only changed through UpdateProgress().
//    Constructors ... one for a new record, one for a record loaded from the database.
//    Methods ........ Validate() and UpdateProgress() hold the maintenance rules.
// ======================================================================================================
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

/// <summary>
/// One inspection, repair, cleaning, replacement or preventive-maintenance job on a piece of equipment.
/// Progress is changed only through UpdateProgress(), which enforces the rules (a finished record is locked;
/// a completed job needs a result).
/// </summary>
public class MaintenanceRecord
{
    public static readonly string[] Types = { "Repair", "Inspection", "Cleaning", "Replacement", "Preventive Maintenance" };
    public static readonly string[] Statuses = { "Scheduled", "In Progress", "Completed", "Cancelled" };

    // [OOP: Encapsulation] Private fields behind validating properties.
    private string _type = "Inspection";
    private string _status = "In Progress";
    private string _description = "";
    private decimal _cost;

    // [OOP: Constructor] #1: creates a NEW maintenance record. The type and status are checked against the
    // allowed lists by the property setters, so an invalid record cannot be built.
    public MaintenanceRecord(int equipmentId, string maintenanceType, string maintenanceStatus, string description)
    {
        EquipmentId = equipmentId;
        MaintenanceType = maintenanceType;
        MaintenanceStatus = maintenanceStatus;
        Description = description;
        StartedAt = DateTime.Now;
    }

    // [OOP: Constructor] #2 (overload): rebuilds a record loaded from the database; reuses #1 with ": this(...)".
    public MaintenanceRecord(int maintenanceId, int equipmentId, int? reportId, int? technicianId, string maintenanceType,
                             string maintenanceStatus, string description, string? actionTaken, string? result, decimal cost,
                             DateTime startedAt, DateTime? completedAt)
        : this(equipmentId, maintenanceType, maintenanceStatus, description)
    {
        MaintenanceId = maintenanceId;
        ReportId = reportId;
        TechnicianId = technicianId;
        ActionTaken = actionTaken;
        Result = result;
        Cost = cost;
        StartedAt = startedAt;
        CompletedAt = completedAt;
    }

    // [OOP: Encapsulation] Values that must never be changed from outside have a private setter.
    public int MaintenanceId { get; private set; }
    public int EquipmentId { get; private set; }
    public int? ReportId { get; set; }          // maintenance can exist without a technical report
    public int? TechnicianId { get; set; }
    public string? ActionTaken { get; set; }
    public string? Result { get; set; }
    public DateTime StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    public string MaintenanceType
    {
        get => _type;
        private set => _type = Types.Contains(value) ? value : throw new BusinessRuleException("Choose a valid maintenance type.");
    }

    // [OOP: Encapsulation] "private set": outside code cannot write record.MaintenanceStatus = "Completed";
    // it has to call UpdateProgress(), which enforces the rules.
    public string MaintenanceStatus
    {
        get => _status;
        private set => _status = Statuses.Contains(value) ? value : throw new BusinessRuleException("Choose a valid maintenance status.");
    }

    public string Description { get => _description; private set => _description = ValidationHelper.Required(value, "Description", 4000); }

    public decimal Cost
    {
        get => _cost;
        set => _cost = value >= 0 ? value : throw new BusinessRuleException("Cost cannot be negative.");
    }

    public bool IsFinished => _status == "Completed" || _status == "Cancelled";

    /// <summary>A completed job must say what the result was.</summary>
    // [OOP: Methods] A business rule owned by the object it protects.
    public void Validate()
    {
        if (_status == "Completed" && string.IsNullOrWhiteSpace(Result))
            throw new BusinessRuleException("Enter the result before marking the maintenance as completed.");
    }

    // [OOP: Methods] The only way to move a maintenance job forward. A finished job is locked.
    public void UpdateProgress(string newStatus, string? actionTaken, string? result, decimal cost)
    {
        if (IsFinished) throw new BusinessRuleException($"This record is already {_status.ToLowerInvariant()}.");
        MaintenanceStatus = newStatus;
        ActionTaken = ValidationHelper.Optional(actionTaken, "Action taken", 4000);
        Result = ValidationHelper.Optional(result, "Result", 500);
        Cost = cost;
        Validate();
        if (_status == "Completed") CompletedAt = DateTime.Now;
    }
}
