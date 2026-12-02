// ======================================================================================================
//  OOP CONCEPTS DEMONSTRATED IN THIS FILE (Final Project Guidelines, section 04)
//    Encapsulation .. the status can NOT be set from outside; only ChangeStatus() may change it.
//    Constructors ... one constructor for a brand-new report, one for a report loaded from the database.
//    Methods ........ the report's business rules (workflow, notes, "maintenance first") are its own methods,
//                     not code inside a button click.
// ======================================================================================================
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

/// <summary>
/// A problem report about one piece of equipment. The report protects its own rules: its status can only be
/// changed through ChangeStatus(), which refuses illegal moves, so no other class can set it directly.
/// </summary>
public class TechnicalReport
{
    public static readonly string[] Priorities = { "Low", "Medium", "High", "Critical" };
    public static readonly string[] Statuses = { "Pending", "Reviewing", "In Progress", "Resolved", "Rejected" };

    // [OOP: Encapsulation] Private fields: the data is hidden inside the object.
    private string _title = "";
    private string _description = "";
    private string _priority = "Medium";
    private string _status = "Pending";

    // [OOP: Constructor] #1: creates a NEW report. It always starts as "Pending" and gets its submit time,
    // and the setters used here validate the text, so a report with an empty title can never be created.
    public TechnicalReport(int equipmentId, string issueTitle, string issueDescription, string priority)
    {
        EquipmentId = equipmentId;
        IssueTitle = issueTitle;
        IssueDescription = issueDescription;
        Priority = priority;
        SubmittedAt = DateTime.Now;
    }

    // [OOP: Constructor] #2 (constructor overloading): rebuilds a report that already exists in the database.
    // ": this(...)" reuses constructor #1 for the shared work, then fills in the stored values.
    public TechnicalReport(int reportId, int equipmentId, int laboratoryId, int reportedBy, int? assignedTechnicianId,
                           string issueTitle, string issueDescription, string priority, string status,
                           DateTime submittedAt, DateTime? resolvedAt, string? resolutionNotes)
        : this(equipmentId, issueTitle, issueDescription, priority)
    {
        ReportId = reportId;
        LaboratoryId = laboratoryId;
        ReportedBy = reportedBy;
        AssignedTechnicianId = assignedTechnicianId;
        _status = status;
        SubmittedAt = submittedAt;
        ResolvedAt = resolvedAt;
        ResolutionNotes = resolutionNotes;
    }

    // [OOP: Encapsulation] "private set": anyone may READ these values, but only code inside this class may change them.
    public int ReportId { get; private set; }
    public int EquipmentId { get; private set; }
    public int LaboratoryId { get; private set; }
    public int ReportedBy { get; private set; }
    public int? AssignedTechnicianId { get; private set; }
    public DateTime SubmittedAt { get; private set; }
    public DateTime? ResolvedAt { get; private set; }
    public string? ResolutionNotes { get; private set; }

    // [OOP: Encapsulation] Status has a getter ONLY. There is no way to write "report.Status = ..." from outside.
    public string Status => _status;
    public bool IsClosed => _status == "Resolved" || _status == "Rejected";

    // [OOP: Encapsulation] Controlled properties: the setter checks the value before storing it.
    public string IssueTitle { get => _title; set => _title = ValidationHelper.Required(value, "Issue title", 150); }
    public string IssueDescription { get => _description; set => _description = ValidationHelper.Required(value, "Issue description", 4000); }
    public string Priority
    {
        get => _priority;
        set => _priority = Priorities.Contains(value) ? value : throw new BusinessRuleException("Choose a valid priority.");
    }

    /// <summary>The laboratory comes from the equipment and the reporter from the signed-in user.</summary>
    // [OOP: Methods] A method is the only door through which these two values can be set.
    public void MarkSubmittedBy(int userId, int laboratoryId)
    {
        ReportedBy = userId;
        LaboratoryId = laboratoryId;
    }

    // [OOP: Methods] A business rule inside the object that owns the data: a closed report cannot get a technician.
    public void AssignTo(int technicianId)
    {
        if (IsClosed) throw new BusinessRuleException("This report is closed.");
        AssignedTechnicianId = technicianId;
    }

    /// <summary>The allowed workflow. Resolved and Rejected are final.</summary>
    // [OOP: Methods] "static": belongs to the class, not to one report, so the screen can ask
    // "what may a Pending report become?" without needing a report object.
    public static List<string> NextStatuses(string current) => current switch
    {
        "Pending" => new() { "Reviewing", "Rejected" },
        "Reviewing" => new() { "In Progress", "Rejected" },
        "In Progress" => new() { "Reviewing", "Resolved" },
        _ => new()
    };

    // [OOP: Methods] The report's main business method. ALL the workflow rules are here, in one place,
    // so they cannot be forgotten or bypassed by any button click handler.
    public void ChangeStatus(string newStatus, string? notes, bool hasCompletedMaintenance)
    {
        if (!NextStatuses(_status).Contains(newStatus))
            throw new BusinessRuleException($"A report that is \"{_status}\" cannot move to \"{newStatus}\".");

        string? cleanNotes = ValidationHelper.Optional(notes, "Notes", 2000);
        if ((newStatus == "Resolved" || newStatus == "Rejected") && cleanNotes == null)
            throw new BusinessRuleException($"Please explain why the report is {newStatus.ToLowerInvariant()} (notes are required).");
        if (newStatus == "Resolved" && !hasCompletedMaintenance)
            throw new BusinessRuleException("Record and complete at least one maintenance activity linked to this report before resolving it.");

        _status = newStatus;                                  // the ONLY line in the program that changes the status
        if (cleanNotes != null) ResolutionNotes = cleanNotes;
        if (newStatus == "Resolved") ResolvedAt = DateTime.Now;
    }
}
