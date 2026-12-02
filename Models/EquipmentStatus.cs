// OOP IN THIS FILE: Encapsulation (validated properties) and Methods (static rule checks shared by the services).
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

/// <summary>One entry in an equipment's status history. Physical condition and availability are separate properties.</summary>
public class EquipmentStatus
{
    public static readonly string[] Conditions = { "Excellent", "Good", "Fair", "Poor", "Damaged" };
    public static readonly string[] Availabilities = { "Available", "In Use", "Under Maintenance", "Unavailable" };

    // [OOP: Methods] A shared business rule: both values must be known options. One method, used by
    // EquipmentService, so the rule is written once and cannot drift between screens.
    public static void Require(string condition, string availability)
    {
        if (!Conditions.Contains(condition)) throw new BusinessRuleException("Choose a valid physical condition.");
        if (!Availabilities.Contains(availability)) throw new BusinessRuleException("Choose a valid availability.");
    }

    /// <summary>Same check, but null means "leave unchanged".</summary>
    public static void RequireOptional(string? condition, string? availability)
    {
        if (condition != null && !Conditions.Contains(condition)) throw new BusinessRuleException("Choose a valid physical condition.");
        if (availability != null && !Availabilities.Contains(availability)) throw new BusinessRuleException("Choose a valid availability.");
    }

    // [OOP: Encapsulation] Private fields: only the validated properties below can change them.
    private string _condition = "Good";
    private string _availability = "Available";

    public int StatusId { get; set; }
    public int EquipmentId { get; set; }
    public string? Remarks { get; set; }
    public int? UpdatedBy { get; set; }
    public DateTime UpdatedAt { get; set; }

    public string PhysicalCondition
    {
        get => _condition;
        set => _condition = Conditions.Contains(value) ? value : throw new BusinessRuleException("Choose a valid physical condition.");
    }

    public string Availability
    {
        get => _availability;
        set => _availability = Availabilities.Contains(value) ? value : throw new BusinessRuleException("Choose a valid availability.");
    }
}
