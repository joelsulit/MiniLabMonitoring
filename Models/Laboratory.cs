// OOP IN THIS FILE: Encapsulation (validated properties) and Constructor overloading (an empty one and a full one).
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

public class Laboratory
{
    // [OOP: Encapsulation] Private fields behind controlled properties.
    private string _name = "";
    private string _location = "PLV-CEIT Building";

    public int LaboratoryId { get; set; }
    public string LaboratoryName { get => _name; set => _name = ValidationHelper.Required(value, "Laboratory name", 50); }
    public string Location { get => _location; set => _location = ValidationHelper.Required(value, "Location", 150); }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;     // default value when a laboratory is created

    // [OOP: Constructor] Overload #1: an empty laboratory for the "Add laboratory" form.
    public Laboratory() { }

    // [OOP: Constructor] Overload #2: a fully initialized laboratory (used when loading from the database).
    public Laboratory(int id, string name, string location, string? description, bool isActive)
    {
        LaboratoryId = id;
        LaboratoryName = name;       // goes through the validating setter
        Location = location;
        Description = description;
        IsActive = isActive;
    }
}
