// ======================================================================================================
//  OOP CONCEPTS DEMONSTRATED IN THIS FILE (Final Project Guidelines, section 04)
//    Abstraction .... User is an ABSTRACT class: there is no such thing as "just a user", only an Admin,
//                     a VitsOfficer, a TechnicalOfficer or a Viewer.
//    Encapsulation .. private fields + properties that validate before they accept a value.
//    Constructor .... a protected constructor that every subclass must call.
//    Inheritance .... Admin, VitsOfficer, TechnicalOfficer and Viewer all inherit from User.
//    Polymorphism ... virtual members (HasPermission, GetDashboardSections, ...) that each subclass overrides.
// ======================================================================================================
using MiniLabMonitoring.Helpers;

namespace MiniLabMonitoring.Models;

public static class RoleNames
{
    public const string Admin = "System Administrator";
    public const string VitsOfficer = "VITS Officer";
    public const string TechnicalOfficer = "Technical Officer";
    public const string Viewer = "Viewer";
}

/// <summary>The blocks of information each role sees on the dashboard.</summary>
public enum DashboardSection
{
    LabStats, PendingReports, RecentMaintenance, RecentActivity,
    AssignedReports, MyMaintenance, UnderMaintenance,
    NeedsAttention, MySubmittedReports,
    TodaySchedules, ConditionSummary
}

/// <summary>
/// Base class for every signed-in person.
/// </summary>
// [OOP: Abstraction] "abstract" means this class cannot be created with "new User(...)".
// It only describes what ALL users have in common; the subclasses supply the role-specific behaviour.
public abstract class User
{
    // [OOP: Encapsulation] The fields are PRIVATE: no other class can read or change them directly.
    // The only way in or out is through the properties below, which can check the value first.
    private readonly int _userId;          // readonly: set once in the constructor, never changed again
    private string _username;
    private string _firstName;
    private string? _middleInitial;
    private string _lastName;
    private string? _suffix;
    private string? _positionTitle;

    // [OOP: Constructor] Initializes a new object. It is "protected", so only the subclasses can call it
    // (through ": base(...)"), which guarantees that no User is ever created without these details.
    protected User(int userId, string username, string firstName, string? middleInitial, string lastName,
                   string? suffix, string? positionTitle, bool mustChangePassword)
    {
        _userId = userId;
        _username = ValidationHelper.Required(username, "Username", 50);      // validation happens at creation time
        _firstName = ValidationHelper.Required(firstName, "First name", 100);
        _middleInitial = middleInitial;
        _lastName = ValidationHelper.Required(lastName, "Last name", 100);
        _suffix = suffix;
        _positionTitle = positionTitle;
        MustChangePassword = mustChangePassword;
    }

    // [OOP: Encapsulation] Read-only property (no setter): outside code can see the id but can never change it.
    public int UserId => _userId;

    // [OOP: Encapsulation] Controlled properties: "set" validates the value before storing it, so an
    // invalid object can never exist. (Required throws a BusinessRuleException when the value is empty.)
    public string Username { get => _username; set => _username = ValidationHelper.Required(value, "Username", 50); }
    public string FirstName { get => _firstName; set => _firstName = ValidationHelper.Required(value, "First name", 100); }
    public string? MiddleInitial { get => _middleInitial; set => _middleInitial = ValidationHelper.Optional(value, "Middle initial", 5); }
    public string LastName { get => _lastName; set => _lastName = ValidationHelper.Required(value, "Last name", 100); }
    public string? Suffix { get => _suffix; set => _suffix = ValidationHelper.Optional(value, "Suffix", 10); }
    public string? PositionTitle { get => _positionTitle; set => _positionTitle = ValidationHelper.Optional(value, "Position", 100); }
    public bool MustChangePassword { get; }

    // [OOP: Methods] A calculated property: the OFFICIAL POSITION to show on screen (e.g. "VITS President"); when no
    // position is stored it falls back to the role name. Screens use this instead of repeating the same if-statement.
    public string DisplayPosition => string.IsNullOrWhiteSpace(_positionTitle) ? RoleName : _positionTitle!;

    // [OOP: Methods] A "calculated" property: builds the display name from the separate parts.
    public string FullName =>
        string.Join(" ", new[] { FirstName, string.IsNullOrWhiteSpace(MiddleInitial) ? null : MiddleInitial.TrimEnd('.') + ".", LastName, Suffix }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

    // ---------------------------------------------------------------------------------------------
    // Role-specific behaviour. Every subclass answers these questions in its own way.
    // ---------------------------------------------------------------------------------------------

    // [OOP: Abstraction] "abstract" member: NO body here. Every subclass is FORCED to provide one.
    public abstract string RoleName { get; }

    // [OOP: Polymorphism] "virtual" member: has a safe default (nobody may do anything) that each subclass
    // OVERRIDES. The rest of the program calls user.HasPermission(...) on a plain "User" variable and
    // C# runs the version belonging to the real object (Admin, VitsOfficer, ...) at run time.
    public virtual bool HasPermission(Permission permission) => false;
    public virtual DashboardSection[] GetDashboardSections() => Array.Empty<DashboardSection>();
    public virtual string DashboardHeading => "Dashboard";

    /// <summary>Technical officers only track the reports they submitted themselves.</summary>
    public virtual bool SeesOnlyOwnReports => false;

    // [OOP: Abstraction] A FACTORY method: callers say which role they need and get the correct subclass back
    // as the base type "User". They never need to know about Admin, VitsOfficer, etc.
    public static User? Create(string? roleName, int userId, string username, string firstName, string? middleInitial,
                               string lastName, string? suffix, string? positionTitle, bool mustChangePassword) =>
        roleName switch
        {
            RoleNames.Admin => new Admin(userId, username, firstName, middleInitial, lastName, suffix, positionTitle, mustChangePassword),
            RoleNames.VitsOfficer => new VitsOfficer(userId, username, firstName, middleInitial, lastName, suffix, positionTitle, mustChangePassword),
            RoleNames.TechnicalOfficer => new TechnicalOfficer(userId, username, firstName, middleInitial, lastName, suffix, positionTitle, mustChangePassword),
            RoleNames.Viewer => new Viewer(userId, username, firstName, middleInitial, lastName, suffix, positionTitle, mustChangePassword),
            _ => null
        };
}
