// OOP IN THIS FILE: Encapsulation (validated properties), Methods (Validate, OverlapsWith = a real business rule in C#).
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

/// <summary>One planned use of a laboratory. This is planned usage, not live occupancy.</summary>
public class LaboratorySchedule
{
    public static readonly string[] Days = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

    // [OOP: Encapsulation] Private fields; the properties below validate before storing.
    private string _day = "Monday";
    private string _section = "", _subject = "", _professor = "";

    public int ScheduleId { get; set; }
    public int LaboratoryId { get; set; }
    public string SectionName { get => _section; set => _section = ValidationHelper.Required(value, "Section", 50); }
    public string SubjectCode { get => _subject; set => _subject = ValidationHelper.Required(value, "Subject code", 50); }
    public string ProfessorName { get => _professor; set => _professor = ValidationHelper.Required(value, "Professor", 100); }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    // [OOP: Encapsulation] A day that is not Monday..Sunday is rejected the moment it is assigned.
    public string DayOfWeek
    {
        get => _day;
        set => _day = Days.Contains(value) ? value : throw new BusinessRuleException("Choose a valid day of the week.");
    }

    // [OOP: Methods] The object checks its own consistency.
    public void Validate()
    {
        if (EndTime <= StartTime) throw new BusinessRuleException("End time must be later than start time.");
    }

    /// <summary>The overlap rule from the spec: new_start &lt; existing_end AND new_end &gt; existing_start (same laboratory and day).</summary>
    // [OOP: Methods] The schedule conflict rule is written in C# (not hidden in SQL): one schedule object
    // asks another "do we overlap?". ScheduleService.FindConflictsAsync calls this for every schedule on that day.
    public bool OverlapsWith(LaboratorySchedule other) =>
        LaboratoryId == other.LaboratoryId && DayOfWeek == other.DayOfWeek &&
        StartTime < other.EndTime && EndTime > other.StartTime;
}
