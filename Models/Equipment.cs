// OOP IN THIS FILE: Encapsulation (private fields, validating setters, a normalizing setter for the asset tag).
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

public class Equipment
{
    // [OOP: Encapsulation] Private fields: the values are protected inside the object.
    private string _assetTag = "";
    private string _equipmentName = "";
    private decimal? _purchaseCost;

    // [OOP: Constructor] No parameters on purpose: the "Register equipment" form and the repository fill the
    // object property by property, and every property setter below validates what it receives.

    public int EquipmentId { get; set; }

    // [OOP: Encapsulation] The setter cleans the value (trim, UPPER CASE) and refuses an empty tag,
    // so every asset tag stored in the system has the same format.
    public string AssetTag { get => _assetTag; set => _assetTag = ValidationHelper.Required(value, "Asset tag", 50).ToUpperInvariant(); }
    public string EquipmentName { get => _equipmentName; set => _equipmentName = ValidationHelper.Required(value, "Equipment name", 150); }
    public int CategoryId { get; set; }
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public string? SerialNumber { get; set; }
    public string? Specifications { get; set; }      // CPU, RAM, operating system, BIOS, power supply, peripherals
    public int LaboratoryId { get; set; }
    public DateOnly? AcquisitionDate { get; set; }
    public string? Remarks { get; set; }
    public DateTime RegisteredAt { get; set; }

    // [OOP: Encapsulation] A negative cost is impossible: the setter throws before the value is stored.
    public decimal? PurchaseCost
    {
        get => _purchaseCost;
        set
        {
            if (value < 0) throw new BusinessRuleException("Purchase cost cannot be negative.");
            _purchaseCost = value;
        }
    }
}
