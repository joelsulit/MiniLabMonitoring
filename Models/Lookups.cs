// OOP IN THIS FILE: a small value type (record) and a class with a static method that parses text into an object.
namespace MiniLabMonitoring.Models;

/// <summary>An id + display text pair used to fill combo boxes.</summary>
// [OOP: Encapsulation] A "record" is an immutable data holder: once created, its values cannot be changed.
public record LookupItem(int Id, string Text)
{
    // [OOP: Polymorphism] "override" replaces object.ToString(), so a ComboBox can show Text for any item.
    public override string ToString() => Text;
}

public class Section
{
    public int SectionId { get; set; }
    public string SectionName { get; set; } = "";
    public string Course { get; set; } = "";
    public int? YearLevel { get; set; }

    /// <summary>"BSIT 2-14" -> course BSIT, year 2. "BSEE" -> course BSEE, no year.</summary>
    // [OOP: Methods] A static factory method: turns raw text into a ready-to-use Section object.
    public static Section Parse(string name)
    {
        string trimmed = name.Trim();
        var parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        int? year = null;
        if (parts.Length == 2)
        {
            string yearText = parts[1].Split('-')[0];
            if (int.TryParse(yearText, out int y) && y >= 1 && y <= 6) year = y;
        }
        return new Section { SectionName = trimmed, Course = parts.Length > 0 ? parts[0] : trimmed, YearLevel = year };
    }
}
